using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Models;
using Ysa14.Business.Security;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>A sacrament meeting program (YSA.SacramentPrograms): one per Sunday.</summary>
public sealed class ProgramDoc
{
    public string Id { get; set; } = "";
    /// <summary>"yyyy-MM-dd", a Sunday. At most one active program per date.</summary>
    public string? Date { get; set; }
    /// <summary>regular, fast (fast and testimony meeting), conference (no ward meeting) or other.</summary>
    public string? Type { get; set; }
    public string? Presiding { get; set; }
    public string? Conducting { get; set; }
    public string? Organist { get; set; }
    public string? Chorister { get; set; }
    public string? OpeningHymn { get; set; }
    public string? OpeningPrayer { get; set; }
    /// <summary>One per line.</summary>
    public string? Announcements { get; set; }
    /// <summary>One per line.</summary>
    public string? Releases { get; set; }
    /// <summary>One per line.</summary>
    public string? Sustainings { get; set; }
    /// <summary>Other ward or stake business (confirmations, ordinations, baby blessings), one per line.</summary>
    public string? Business { get; set; }
    public string? SacramentHymn { get; set; }
    /// <summary>After the sacrament, in order: talks, the intermediate hymn, musical numbers, testimonies.</summary>
    public List<ProgramPartDoc>? Parts { get; set; }
    public string? ClosingHymn { get; set; }
    public string? ClosingPrayer { get; set; }
    /// <summary>Not part of the printed program.</summary>
    public string? Notes { get; set; }
    /// <summary>draft, ready (for the bishopric to review) or approved. Only a SuperAdmin approves.</summary>
    public string? Status { get; set; }
    /// <summary>Read only: who approved it (email).</summary>
    public string? ApprovedBy { get; set; }
    /// <summary>Read only: when it was approved (Unix ms).</summary>
    public long? Approved { get; set; }
    public long? Updated { get; set; }
}

/// <summary>One part of the program after the sacrament.</summary>
public sealed class ProgramPartDoc
{
    /// <summary>talk, youth, testimony, hymn, musical or other.</summary>
    public string? Type { get; set; }
    /// <summary>The speaker or performer, or the hymn ("#99 Acompáñame").</summary>
    public string? Name { get; set; }
    public string? Topic { get; set; }
    /// <summary>Optional member proxy, when the speaker is a ward member.</summary>
    public string? MemberId { get; set; }
}

/// <summary>
/// The sacrament meeting program. Leaders, Admins and SuperAdmins (<see cref="Roles.ProgramEditors"/>) see and edit it;
/// Members never do. Only a SuperAdmin (the bishopric) approves a program, and once approved only a SuperAdmin may change
/// or delete it.
/// </summary>
public interface IProgramsFacade
{
    Task<DSMEnvelope<List<ProgramDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, ProgramDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class ProgramsFacade(IUnitOfWork uow, ICurrentUser user) : IProgramsFacade
{
    public static readonly string[] Types = ["regular", "fast", "conference", "other"];
    public static readonly string[] Statuses = ["draft", "ready", "approved"];
    public static readonly string[] PartTypes = ["talk", "youth", "testimony", "hymn", "musical", "other"];
    private const int MaxParts = 30;
    private const string Approved = "approved";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public Task<DSMEnvelope<List<ProgramDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<ProgramDoc>>(nameof(ProgramsFacade), async envelope =>
        {
            if (!user.CanEditPrograms) return envelope.Forbidden();
            var rows = await uow.SacramentPrograms.Query().Where(p => p.IsActive)
                .OrderByDescending(p => p.ProgramDate).ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(ToDoc).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, ProgramDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(ProgramsFacade), async envelope =>
        {
            if (!user.CanEditPrograms) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.SacramentProgram)) return envelope.Invalid("id", "Not a program id.");

            var errors = new ValidationErrorCollector();
            var date = errors.Date(doc.Date, "date");
            if (date is null && !errors.GetErrors().ContainsKey("date")) errors.AddError("date", "date is required.");
            else if (date is { } d && d.DayOfWeek != DayOfWeek.Sunday) errors.AddError("date", "date must be a Sunday.");
            var type = errors.OneOf(doc.Type, "type", "regular", Types);
            var status = errors.OneOf(doc.Status, "status", "draft", Statuses);
            var presiding = errors.Text(doc.Presiding, "presiding", 150);
            var conducting = errors.Text(doc.Conducting, "conducting", 150);
            var organist = errors.Text(doc.Organist, "organist", 150);
            var chorister = errors.Text(doc.Chorister, "chorister", 150);
            var openingHymn = errors.Text(doc.OpeningHymn, "openingHymn", 150);
            var openingPrayer = errors.Text(doc.OpeningPrayer, "openingPrayer", 150);
            var announcements = errors.Text(doc.Announcements, "announcements", 4000);
            var releases = errors.Text(doc.Releases, "releases", 4000);
            var sustainings = errors.Text(doc.Sustainings, "sustainings", 4000);
            var business = errors.Text(doc.Business, "business", 4000);
            var sacramentHymn = errors.Text(doc.SacramentHymn, "sacramentHymn", 150);
            var closingHymn = errors.Text(doc.ClosingHymn, "closingHymn", 150);
            var closingPrayer = errors.Text(doc.ClosingPrayer, "closingPrayer", 150);
            var notes = errors.Text(doc.Notes, "notes", 4000);
            var parts = CleanParts(errors, doc.Parts);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            // Approving is the bishopric's.
            if (status == Approved && !user.IsSuperAdmin) return envelope.Forbidden();

            var row = await uow.SacramentPrograms.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id, cancellationToken);
            if (row is null)
            {
                row = new SacramentProgram { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.SacramentPrograms.AddAsync(row, cancellationToken);
            }
            else if (!row.IsActive)
            {
                return envelope.NotFound("Program");
            }
            else if (row.Status == Approved && !user.IsSuperAdmin)
            {
                // Once the bishopric approved it, only the bishopric changes it (or reopens it).
                return envelope.Forbidden();
            }

            // One program per Sunday (UX_SacramentPrograms_ProgramDate enforces it too).
            if (await uow.SacramentPrograms.Query()
                    .AnyAsync(p => p.IsActive && p.ProgramDate == date!.Value && p.Proxy != id, cancellationToken))
                return envelope.Invalid("date", "There is already a program for that Sunday.");

            row.ProgramDate = date!.Value;
            row.MeetingType = type;
            row.Presiding = presiding;
            row.Conducting = conducting;
            row.Organist = organist;
            row.Chorister = chorister;
            row.OpeningHymn = openingHymn;
            row.OpeningPrayer = openingPrayer;
            row.Announcements = announcements;
            row.Releases = releases;
            row.Sustainings = sustainings;
            row.WardBusiness = business;
            row.SacramentHymn = sacramentHymn;
            row.Parts = parts.Count == 0 ? null : JsonSerializer.Serialize(parts, Json);
            row.ClosingHymn = closingHymn;
            row.ClosingPrayer = closingPrayer;
            row.Notes = notes;
            if (status == Approved && row.Status != Approved)
            {
                row.ApprovedBy = user.Email;
                row.ApprovedDate = DateTimeOffset.UtcNow;
            }
            else if (status != Approved)
            {
                row.ApprovedBy = null;
                row.ApprovedDate = null;
            }
            row.Status = status;

            try
            {
                await uow.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("UX_SacramentPrograms_ProgramDate") == true)
            {
                return envelope.Invalid("date", "There is already a program for that Sunday.");
            }
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(ProgramsFacade), async envelope =>
        {
            if (!user.CanEditPrograms) return envelope.Forbidden();
            var row = await uow.SacramentPrograms.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id && p.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Program");
            if (row.Status == Approved && !user.IsSuperAdmin) return envelope.Forbidden();
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    private static List<ProgramPartDoc> CleanParts(ValidationErrorCollector errors, List<ProgramPartDoc>? parts)
    {
        var result = new List<ProgramPartDoc>();
        if (parts is null) return result;
        if (parts.Count > MaxParts)
        {
            errors.AddError("parts", $"At most {MaxParts} parts.");
            return result;
        }
        for (var i = 0; i < parts.Count; i++)
        {
            var p = parts[i] ?? new ProgramPartDoc();
            var part = new ProgramPartDoc
            {
                Type = errors.OneOf(p.Type, $"parts[{i}].type", "talk", PartTypes),
                Name = errors.Text(p.Name, $"parts[{i}].name", 200),
                Topic = errors.Text(p.Topic, $"parts[{i}].topic", 200),
                MemberId = string.IsNullOrWhiteSpace(p.MemberId) ? null : p.MemberId.Trim(),
            };
            if (part.MemberId is not null && !ProxyIds.IsValid(part.MemberId, ProxyIds.Member))
                errors.AddError($"parts[{i}].memberId", "Not a member id.");
            // An empty row is kept: the page starts a program with placeholder rows (talk, intermediate hymn, talk).
            result.Add(part);
        }
        return result;
    }

    private static List<ProgramPartDoc>? ReadParts(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<List<ProgramPartDoc>>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ProgramDoc ToDoc(SacramentProgram p) => new()
    {
        Id = p.Proxy,
        Date = FacadeKit.Day(p.ProgramDate),
        Type = p.MeetingType,
        Presiding = p.Presiding,
        Conducting = p.Conducting,
        Organist = p.Organist,
        Chorister = p.Chorister,
        OpeningHymn = p.OpeningHymn,
        OpeningPrayer = p.OpeningPrayer,
        Announcements = p.Announcements,
        Releases = p.Releases,
        Sustainings = p.Sustainings,
        Business = p.WardBusiness,
        SacramentHymn = p.SacramentHymn,
        Parts = ReadParts(p.Parts),
        ClosingHymn = p.ClosingHymn,
        ClosingPrayer = p.ClosingPrayer,
        Notes = p.Notes,
        Status = p.Status,
        ApprovedBy = p.ApprovedBy,
        Approved = p.ApprovedDate is { } a ? FacadeKit.Ms(a) : null,
        Updated = FacadeKit.Ms(p.ModifiedDate),
    };
}
