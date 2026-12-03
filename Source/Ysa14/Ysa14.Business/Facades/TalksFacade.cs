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

/// <summary>A sacrament meeting talk, prayer or testimony assignment (YSA.Talks).</summary>
public sealed class TalkDoc
{
    public string Id { get; set; } = "";
    /// <summary>Member proxy, or empty for a visitor (then <see cref="Name"/>).</summary>
    public string? MemberId { get; set; }
    public string? Name { get; set; }
    /// <summary>"yyyy-MM-dd".</summary>
    public string? Date { get; set; }
    /// <summary>talk, youth, testimony or prayer.</summary>
    public string? Kind { get; set; }
    public string? Topic { get; set; }
    /// <summary>assigned, given or declined.</summary>
    public string? Status { get; set; }
    public string? Notes { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A member in the speaker suggestions.</summary>
public sealed record SpeakerSuggestionDto(
    string MemberId,
    string? LastTalkDate,
    int TalksLast12Months,
    string? LastPrayerDate,
    string? NextAssignedDate);

/// <summary>The talk tracker. Admins only: Members never see who spoke or was asked.</summary>
public interface ITalksFacade
{
    Task<DSMEnvelope<List<TalkDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, TalkDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Active members ranked for the next talk: never spoken first, then the oldest last talk. With
    /// <paramref name="excludeWithinMonths"/>, people who gave a talk in that many months are left out.
    /// </summary>
    Task<DSMEnvelope<List<SpeakerSuggestionDto>>> SuggestionsAsync(int? excludeWithinMonths, int? limit, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class TalksFacade(IUnitOfWork uow, ICurrentUser user) : ITalksFacade
{
    public static readonly string[] Kinds = ["talk", "youth", "testimony", "prayer"];
    public static readonly string[] Statuses = ["assigned", "given", "declined"];

    public Task<DSMEnvelope<List<TalkDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<TalkDoc>>(nameof(TalksFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var rows = await uow.Talks.Query().Where(t => t.IsActive)
                .Select(t => new { t, MemberProxy = t.Member != null ? t.Member.Proxy : null })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(r => new TalkDoc
            {
                Id = r.t.Proxy,
                MemberId = r.MemberProxy,
                Name = r.t.PersonName,
                Date = FacadeKit.Day(r.t.TalkDate),
                Kind = r.t.Kind,
                Topic = r.t.Topic,
                Status = r.t.Status,
                Notes = r.t.Notes,
                Updated = FacadeKit.Ms(r.t.ModifiedDate),
            }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, TalkDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(TalksFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.Talk)) return envelope.Invalid("id", "Not a talk id.");

            var errors = new ValidationErrorCollector();
            var name = errors.Text(doc.Name, "name", 200);
            var date = errors.Date(doc.Date, "date");
            if (date is null && !errors.GetErrors().ContainsKey("date")) errors.AddError("date", "date is required.");
            var kind = errors.OneOf(doc.Kind, "kind", "talk", Kinds);
            var status = errors.OneOf(doc.Status, "status", "assigned", Statuses);
            var topic = errors.Text(doc.Topic, "topic", 200);
            var notes = errors.Text(doc.Notes, "notes", 2000);
            var memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
            Lookups.RequirePerson(errors, memberId, name);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.Talks.Query(asNoTracking: false).FirstOrDefaultAsync(t => t.Proxy == id, cancellationToken);
            if (row is null)
            {
                row = new Talk { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.Talks.AddAsync(row, cancellationToken);
            }
            else if (!row.IsActive)
            {
                return envelope.NotFound("Talk");
            }

            row.MemberId = memberId;
            row.PersonName = name;
            row.TalkDate = date!.Value;
            row.Kind = kind;
            row.Topic = topic;
            row.Status = status;
            row.Notes = notes;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(TalksFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var row = await uow.Talks.Query(asNoTracking: false).FirstOrDefaultAsync(t => t.Proxy == id && t.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Talk");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<List<SpeakerSuggestionDto>>> SuggestionsAsync(int? excludeWithinMonths, int? limit, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<SpeakerSuggestionDto>>(nameof(TalksFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (excludeWithinMonths is < 0 or > 120) return envelope.Invalid("within", "within must be between 0 and 120 months.");
            if (limit is < 1 or > 1000) return envelope.Invalid("limit", "limit must be between 1 and 1000.");

            var query = uow.SpeakerStats;
            if (excludeWithinMonths is { } months and > 0)
            {
                var cutoff = DateTime.Today.AddMonths(-months);
                query = query.Where(s => s.LastTalkDate == null || s.LastTalkDate < cutoff);
            }

            var rows = await query
                .OrderBy(s => s.LastTalkDate == null ? 0 : 1)
                .ThenBy(s => s.LastTalkDate)
                .ThenBy(s => s.TalksLast12Months)
                .ThenBy(s => s.MemberProxy)
                .Take(limit ?? 1000)
                .ToListAsync(cancellationToken);

            return envelope.Succeed(rows.Select(s => new SpeakerSuggestionDto(
                s.MemberProxy,
                FacadeKit.Day(s.LastTalkDate),
                s.TalksLast12Months ?? 0,
                FacadeKit.Day(s.LastPrayerDate),
                FacadeKit.Day(s.NextAssignedDate))).ToList());
        });
}
