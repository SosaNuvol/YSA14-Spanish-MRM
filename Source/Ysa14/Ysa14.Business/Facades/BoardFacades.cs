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

/// <summary>Allowed values, kept in step with the CHECK constraints in Database/Tables/YSA.</summary>
public static class Stages
{
    public static readonly string[] Callings = ["proposed", "approved", "extended", "accepted", "sustained", "setapart", "noreply"];
    public static readonly string[] Missionaries = ["interested", "preparing", "papers", "submitted", "called", "endowed", "field"];
    public static readonly string[] Converts = ["baptized", "confirmed", "aaronic", "limited", "serving", "melch", "prep", "endowed"];
    public static readonly string[] Kinds = ["call", "release"];
    public static readonly string[] MeetingTypes = ["bishopric", "council"];
}

/// <summary>Looks up the numeric ids behind proxies and codes.</summary>
internal static class Lookups
{
    /// <summary>The MemberID for a member proxy; adds an error when it is not an active member. Empty means none.</summary>
    public static async Task<int?> MemberIdAsync(IUnitOfWork uow, ValidationErrorCollector errors, string? proxy, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(proxy)) return null;
        var id = await uow.Members.Query().Where(m => m.Proxy == proxy && m.IsActive)
            .Select(m => (int?)m.MemberID).FirstOrDefaultAsync(ct);
        if (id is null) errors.AddError("memberId", "That member does not exist.");
        return id;
    }

    /// <summary>Requires a member or a name, as the tables' CK_*_Person constraints do.</summary>
    public static void RequirePerson(ValidationErrorCollector errors, int? memberId, string? name)
    {
        if (memberId is null && name is null) errors.AddError("name", "Pick a member or type a name.");
    }
}

/// <summary>The callings board (YSA.Callings).</summary>
public interface ICallingsFacade
{
    /// <summary>SuperAdmins and Admins: every active row. Leaders and Members: only current callings (done calls not released), directory fields.</summary>
    Task<DSMEnvelope<List<CallingDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, CallingDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>SuperAdmins and Admins: what happened to a card and who did it, oldest first.</summary>
    Task<DSMEnvelope<CallingHistoryList>> HistoryAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class CallingsFacade(IUnitOfWork uow, ICurrentUser user) : ICallingsFacade
{
    public Task<DSMEnvelope<List<CallingDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<CallingDoc>>(nameof(CallingsFacade), async envelope =>
        {
            if (!user.CanManageCallings)
            {
                var current = await uow.Directory.ToListAsync(cancellationToken);
                return envelope.Succeed(current.Select(d => new CallingDoc
                {
                    Id = d.CallingProxy,
                    MemberId = d.MemberProxy,
                    Name = d.PersonName,
                    Position = d.Position,
                    Org = d.OrganizationCode,
                    NodeCode = d.CallingNodeCode,
                    Since = FacadeKit.Day(d.SinceDate),
                    Kind = "call",
                    Done = true,
                    Released = false,
                }).ToList());
            }

            var rows = await uow.Callings.Query().Where(c => c.IsActive)
                .Select(c => new
                {
                    c,
                    MemberProxy = c.Member != null ? c.Member.Proxy : null,
                    OrgCode = c.Organization != null ? c.Organization.Code : null,
                    NodeCode = c.CallingNode != null ? c.CallingNode.Code : null,
                })
                .ToListAsync(cancellationToken);

            // A release points at the calling it releases; that calling may already be inactive.
            var proxies = rows.ToDictionary(r => r.c.CallingID, r => r.c.Proxy);
            var missing = rows.Where(r => r.c.LinkedCallingId is { } l && !proxies.ContainsKey(l))
                .Select(r => r.c.LinkedCallingId!.Value).Distinct().ToList();
            if (missing.Count > 0)
            {
                foreach (var extra in await uow.Callings.Query().Where(c => missing.Contains(c.CallingID))
                             .Select(c => new { c.CallingID, c.Proxy }).ToListAsync(cancellationToken))
                    proxies[extra.CallingID] = extra.Proxy;
            }

            return envelope.Succeed(rows.Select(r => new CallingDoc
            {
                Id = r.c.Proxy,
                MemberId = r.MemberProxy,
                Name = r.c.PersonName,
                Position = r.c.Position,
                Org = r.OrgCode,
                NodeCode = r.NodeCode,
                Kind = r.c.Kind,
                Stage = r.c.Stage,
                Extender = r.c.ExtendedBy,
                Date = FacadeKit.Day(r.c.TargetDate),
                Since = FacadeKit.Day(r.c.SinceDate),
                Done = r.c.IsDone,
                DoneAt = FacadeKit.Day(r.c.DoneDate),
                Released = r.c.IsReleased,
                ReleasedAt = FacadeKit.Day(r.c.ReleasedDate),
                RelPending = r.c.IsReleasePending,
                Linked = r.c.LinkedCallingId is { } linked && proxies.TryGetValue(linked, out var lp) ? lp : null,
                Notes = r.c.Notes,
                Unresponsive = r.c.IsUnresponsive,
                UnresponsiveAt = FacadeKit.Day(r.c.UnresponsiveDate),
                Updated = FacadeKit.Ms(r.c.ModifiedDate),
            }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, CallingDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(CallingsFacade), async envelope =>
        {
            if (!user.CanManageCallings) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.Calling)) return envelope.Invalid("id", "Not a calling id.");

            var errors = new ValidationErrorCollector();
            var name = errors.Text(doc.Name, "name", 200);
            var position = errors.Text(doc.Position, "position", 150);
            var kind = errors.OneOf(doc.Kind, "kind", "call", Stages.Kinds);
            var stage = errors.OneOf(doc.Stage, "stage", "proposed", Stages.Callings);
            var extender = errors.Text(doc.Extender, "extender", 150);
            var notes = errors.Text(doc.Notes, "notes", 2000);
            var date = errors.Date(doc.Date, "date");
            var since = errors.Date(doc.Since, "since");
            var doneAt = errors.Date(doc.DoneAt, "doneAt");
            var releasedAt = errors.Date(doc.ReleasedAt, "releasedAt");

            var memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
            Lookups.RequirePerson(errors, memberId, name);

            var calling = await uow.Callings.Query(asNoTracking: false).FirstOrDefaultAsync(c => c.Proxy == id, cancellationToken);

            // The catalog calling (a 'calling' node of YSA.CallingNodes) places the calling; then it has no
            // organization of its own. Without one (a calling from before the catalog that still needs review) the old
            // organization code is kept, and an inactive organization is only accepted for a row that already has it.
            int? nodeId = null;
            int? orgId = null;
            if (!string.IsNullOrWhiteSpace(doc.NodeCode))
            {
                var node = await uow.CallingNodes.Query().Where(n => n.Code == doc.NodeCode)
                    .Select(n => new { n.CallingNodeID, n.NodeType, n.NameEs, n.IsActive }).FirstOrDefaultAsync(cancellationToken);
                if (node is null || node.NodeType != "calling" || (!node.IsActive && calling?.CallingNodeId != node.CallingNodeID))
                    errors.AddError("nodeCode", "That calling is not in the catalog.");
                else
                {
                    nodeId = node.CallingNodeID;
                    position = node.NameEs;
                }
            }
            else
            {
                var orgCode = string.IsNullOrWhiteSpace(doc.Org) ? "other" : doc.Org;
                var org = await uow.Organizations.Query().Where(o => o.Code == orgCode)
                    .Select(o => new { o.OrganizationID, o.IsActive }).FirstOrDefaultAsync(cancellationToken);
                if (org is null || (!org.IsActive && calling?.OrganizationId != org.OrganizationID))
                    errors.AddError("org", "Unknown organization. Pick the calling from the catalog.");
                else orgId = org.OrganizationID;
                if (position is null) errors.AddError("position", "position is required.");
            }

            int? linkedId = null;
            if (!string.IsNullOrEmpty(doc.Linked))
            {
                if (kind != "release") errors.AddError("linked", "Only a release links to a calling.");
                linkedId = await uow.Callings.Query().Where(c => c.Proxy == doc.Linked && c.IsActive)
                    .Select(c => (int?)c.CallingID).FirstOrDefaultAsync(cancellationToken);
                if (linkedId is null) errors.AddError("linked", "The linked calling does not exist.");
            }
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var isNew = calling is null;
            if (calling is null)
            {
                calling = new Calling { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.Callings.AddAsync(calling, cancellationToken);
            }
            else if (!calling.IsActive)
            {
                return envelope.NotFound("Calling");
            }
            var before = new CallingState(calling.Stage, calling.IsUnresponsive, calling.IsDone, calling.IsReleased);

            calling.MemberId = memberId;
            calling.PersonName = name;
            calling.Position = position!;
            calling.OrganizationId = orgId;
            calling.CallingNodeId = nodeId;
            calling.Kind = kind;
            calling.Stage = stage;
            calling.LinkedCallingId = linkedId;
            calling.ExtendedBy = extender;
            calling.TargetDate = date;
            calling.SinceDate = since;
            calling.IsDone = doc.Done ?? false;
            calling.DoneDate = doneAt;
            calling.IsReleased = doc.Released ?? false;
            calling.ReleasedDate = releasedAt;
            calling.IsReleasePending = doc.RelPending ?? false;
            calling.Notes = notes;
            // An older page sends no flag: keep it as it was.
            var unresponsive = doc.Unresponsive ?? calling.IsUnresponsive;
            if (unresponsive && !calling.IsUnresponsive) calling.UnresponsiveDate = DateTime.Today;
            if (!unresponsive) calling.UnresponsiveDate = null;
            calling.IsUnresponsive = unresponsive;

            var after = new CallingState(calling.Stage, calling.IsUnresponsive, calling.IsDone, calling.IsReleased);
            foreach (var (action, from, to) in CallingHistoryRules.Events(isNew ? null : before, after))
                await uow.CallingHistory.AddAsync(new CallingHistory { Calling = calling, Action = action, FromStage = from, ToStage = to, ByEmail = Who() }, cancellationToken);

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(calling.Proxy, FacadeKit.Ms(calling.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(CallingsFacade), async envelope =>
        {
            if (!user.CanManageCallings) return envelope.Forbidden();
            var calling = await uow.Callings.Query(asNoTracking: false).FirstOrDefaultAsync(c => c.Proxy == id && c.IsActive, cancellationToken);
            if (calling is null) return envelope.NotFound("Calling");
            calling.IsActive = false;
            await uow.CallingHistory.AddAsync(new CallingHistory { CallingId = calling.CallingID, Action = "deleted", FromStage = calling.Stage, ByEmail = Who() }, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<CallingHistoryList>> HistoryAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<CallingHistoryList>(nameof(CallingsFacade), async envelope =>
        {
            if (!user.CanManageCallings) return envelope.Forbidden();
            var calling = await uow.Callings.Query().Where(c => c.Proxy == id)
                .Select(c => new { c.CallingID, c.CreatedDate, c.CreatedById }).FirstOrDefaultAsync(cancellationToken);
            if (calling is null) return envelope.NotFound("Calling");

            var rows = await uow.CallingHistory.Query().Where(h => h.CallingId == calling.CallingID && h.IsActive)
                .OrderBy(h => h.CreatedDate).ThenBy(h => h.CallingHistoryID)
                .Select(h => new { h.CreatedDate, h.Action, h.FromStage, h.ToStage, h.ByEmail, h.CreatedById })
                .ToListAsync(cancellationToken);

            // Names from the access list, by the email they signed in with or by their UserKey.
            var emails = rows.Where(r => r.ByEmail != null).Select(r => r.ByEmail!).Distinct().ToList();
            var keys = rows.Select(r => r.CreatedById).Append(calling.CreatedById).Distinct().ToList();
            var people = await uow.AppUsers.Query().Where(u => emails.Contains(u.Email) || keys.Contains(u.UserKey))
                .Select(u => new { u.Email, u.UserKey, u.DisplayName }).ToListAsync(cancellationToken);
            string? Name(string? email, Guid key)
            {
                var p = people.FirstOrDefault(u => email != null && string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase))
                        ?? people.FirstOrDefault(u => u.UserKey == key);
                return !string.IsNullOrWhiteSpace(p?.DisplayName) ? p!.DisplayName : p?.Email ?? email;
            }

            var events = rows.Select(r => new CallingHistoryDto(FacadeKit.Ms(r.CreatedDate), r.Action, r.FromStage, r.ToStage, Name(r.ByEmail, r.CreatedById))).ToList();
            // A card from before the history was kept: its creation comes from the card itself (who, only when the
            // app knew who was signed in then).
            if (!rows.Any(r => r.Action == "created"))
                events.Insert(0, new CallingHistoryDto(FacadeKit.Ms(calling.CreatedDate), "created", null, null,
                    calling.CreatedById == CallingHistoryRules.SystemUserKey ? null : Name(null, calling.CreatedById), Recorded: false));
            return envelope.Succeed(new CallingHistoryList(events, CallingHistoryRules.Since));
        });

    private string? Who() => string.IsNullOrWhiteSpace(user.Email) ? null : user.Email;
}

/// <summary>A calling card's state that its history follows.</summary>
public sealed record CallingState(string Stage, bool Unresponsive, bool Done, bool Released);

/// <summary>Which YSA.CallingHistory rows a save writes.</summary>
public static class CallingHistoryRules
{
    /// <summary>The day YSA.CallingHistory started (20261227_1700_AddYSA_CallingHistory).</summary>
    public const string Since = "2026-12-27";

    /// <summary>The CreatedById of rows written without a signed-in person (the column default).</summary>
    public static readonly Guid SystemUserKey = Guid.Parse("E6872B58-52B2-415C-A32B-45805F95A70A");

    /// <summary>The events between two states, in order. <paramref name="before"/> null: a new card.</summary>
    public static List<(string Action, string? From, string? To)> Events(CallingState? before, CallingState after)
    {
        var list = new List<(string, string?, string?)>();
        if (before is null)
        {
            list.Add(("created", null, after.Stage));
            if (after.Unresponsive) list.Add(("flagged", null, null));
            if (after.Done) list.Add(("completed", null, after.Stage));
            if (after.Released) list.Add(("released", null, null));
            return list;
        }
        if (before.Stage != after.Stage) list.Add(("stage", before.Stage, after.Stage));
        if (before.Unresponsive != after.Unresponsive) list.Add((after.Unresponsive ? "flagged" : "unflagged", null, null));
        if (before.Done != after.Done) list.Add((after.Done ? "completed" : "reopened", null, after.Stage));
        if (!before.Released && after.Released) list.Add(("released", null, null));
        return list;
    }
}

/// <summary>The future missionaries board (YSA.MissionaryCandidates). Admins only.</summary>
public interface IMissionariesFacade
{
    Task<DSMEnvelope<List<MissionaryDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, MissionaryDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class MissionariesFacade(IUnitOfWork uow, ICurrentUser user) : IMissionariesFacade
{
    public Task<DSMEnvelope<List<MissionaryDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<MissionaryDoc>>(nameof(MissionariesFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var rows = await uow.MissionaryCandidates.Query().Where(c => c.IsActive)
                .Select(c => new { c, MemberProxy = c.Member != null ? c.Member.Proxy : null })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(r => new MissionaryDoc
            {
                Id = r.c.Proxy,
                MemberId = r.MemberProxy,
                Name = r.c.PersonName,
                Stage = r.c.Stage,
                Mission = r.c.Mission,
                Extender = r.c.Helper,
                Date = FacadeKit.Day(r.c.TargetDate),
                Done = r.c.IsDone,
                DoneAt = FacadeKit.Day(r.c.DoneDate),
                Notes = r.c.Notes,
                Updated = FacadeKit.Ms(r.c.ModifiedDate),
            }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, MissionaryDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(MissionariesFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.MissionaryCandidate)) return envelope.Invalid("id", "Not a missionary id.");

            var errors = new ValidationErrorCollector();
            var name = errors.Text(doc.Name, "name", 200);
            var stage = errors.OneOf(doc.Stage, "stage", "interested", Stages.Missionaries);
            var mission = errors.Text(doc.Mission, "mission", 150);
            var helper = errors.Text(doc.Extender, "extender", 150);
            var notes = errors.Text(doc.Notes, "notes", 2000);
            var date = errors.Date(doc.Date, "date");
            var doneAt = errors.Date(doc.DoneAt, "doneAt");
            var memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
            Lookups.RequirePerson(errors, memberId, name);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.MissionaryCandidates.Query(asNoTracking: false).FirstOrDefaultAsync(c => c.Proxy == id, cancellationToken);
            if (row is null)
            {
                row = new MissionaryCandidate { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.MissionaryCandidates.AddAsync(row, cancellationToken);
            }
            else if (!row.IsActive)
            {
                return envelope.NotFound("Missionary");
            }

            row.MemberId = memberId;
            row.PersonName = name;
            row.Stage = stage;
            row.Mission = mission;
            row.Helper = helper;
            row.TargetDate = date;
            row.IsDone = doc.Done ?? false;
            row.DoneDate = doneAt;
            row.Notes = notes;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MissionariesFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var row = await uow.MissionaryCandidates.Query(asNoTracking: false).FirstOrDefaultAsync(c => c.Proxy == id && c.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Missionary");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}

/// <summary>The new converts board (YSA.NewConverts). Admins only.</summary>
public interface IConvertsFacade
{
    Task<DSMEnvelope<List<ConvertDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, ConvertDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class ConvertsFacade(IUnitOfWork uow, ICurrentUser user) : IConvertsFacade
{
    public Task<DSMEnvelope<List<ConvertDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<ConvertDoc>>(nameof(ConvertsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var rows = await uow.NewConverts.Query().Where(c => c.IsActive)
                .Select(c => new { c, MemberProxy = c.Member != null ? c.Member.Proxy : null })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(r => new ConvertDoc
            {
                Id = r.c.Proxy,
                MemberId = r.MemberProxy,
                Name = r.c.PersonName,
                Stage = r.c.Stage,
                Date = FacadeKit.Day(r.c.BaptismDate),
                Extender = r.c.Ministers,
                Done = r.c.IsDone,
                DoneAt = FacadeKit.Day(r.c.DoneDate),
                Notes = r.c.Notes,
                Updated = FacadeKit.Ms(r.c.ModifiedDate),
            }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, ConvertDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(ConvertsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.NewConvert)) return envelope.Invalid("id", "Not a convert id.");

            var errors = new ValidationErrorCollector();
            var name = errors.Text(doc.Name, "name", 200);
            var stage = errors.OneOf(doc.Stage, "stage", "baptized", Stages.Converts);
            var ministers = errors.Text(doc.Extender, "extender", 200);
            var notes = errors.Text(doc.Notes, "notes", 2000);
            var date = errors.Date(doc.Date, "date");
            var doneAt = errors.Date(doc.DoneAt, "doneAt");
            var memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
            Lookups.RequirePerson(errors, memberId, name);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.NewConverts.Query(asNoTracking: false).FirstOrDefaultAsync(c => c.Proxy == id, cancellationToken);
            if (row is null)
            {
                row = new NewConvert { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.NewConverts.AddAsync(row, cancellationToken);
            }
            else if (!row.IsActive)
            {
                return envelope.NotFound("Convert");
            }

            row.MemberId = memberId;
            row.PersonName = name;
            row.Stage = stage;
            row.BaptismDate = date;
            row.Ministers = ministers;
            row.IsDone = doc.Done ?? false;
            row.DoneDate = doneAt;
            row.Notes = notes;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(ConvertsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var row = await uow.NewConverts.Query(asNoTracking: false).FirstOrDefaultAsync(c => c.Proxy == id && c.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Convert");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}
