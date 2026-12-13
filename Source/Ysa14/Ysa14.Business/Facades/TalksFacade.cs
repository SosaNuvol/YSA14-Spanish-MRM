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
    /// <summary>
    /// Prayers: opening (invocation) or closing (benediction). Talks and youth speakers: first or second talk of the
    /// Sunday, required once the talk is confirmed (the program puts the speaker in that place).
    /// </summary>
    public string? Part { get; set; }
    /// <summary>The topic's title (kept as it was when assigned), or a free-text topic.</summary>
    public string? Topic { get; set; }
    /// <summary>Talk topic proxy (YSA.TalkTopics), or empty. Only active topics are sent.</summary>
    public string? TopicId { get; set; }
    /// <summary>assigned, confirmed (the speaker said yes), given or declined.</summary>
    public string? Status { get; set; }
    public string? Notes { get; set; }
    public long? Updated { get; set; }
}

/// <summary>A member in the talk or prayer suggestions. Talk and prayer stats are kept apart.</summary>
public sealed record SpeakerSuggestionDto(
    string MemberId,
    string? LastTalkDate,
    int TalksLast12Months,
    string? LastPrayerDate,
    string? NextAssignedDate,
    int PrayersLast12Months,
    string? NextAssignedPrayerDate);

/// <summary>The talk tracker. Admins only: Members never see who spoke or was asked.</summary>
public interface ITalksFacade
{
    Task<DSMEnvelope<List<TalkDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, TalkDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Active members ranked for the next talk (<paramref name="kind"/> "talk", the default) or prayer ("prayer"):
    /// never spoken (or prayed) first, then the oldest last one. With <paramref name="excludeWithinMonths"/>, people
    /// who gave one in that many months are left out.
    /// </summary>
    Task<DSMEnvelope<List<SpeakerSuggestionDto>>> SuggestionsAsync(int? excludeWithinMonths, int? limit, CancellationToken cancellationToken = default,
        string? kind = null);
}

/// <inheritdoc />
public sealed class TalksFacade(IUnitOfWork uow, ICurrentUser user) : ITalksFacade
{
    public static readonly string[] Kinds = ["talk", "youth", "testimony", "prayer"];
    public static readonly string[] Statuses = ["assigned", "confirmed", "given", "declined"];
    public static readonly string[] Parts = ["opening", "closing"];
    /// <summary>The order of a talk or youth speaker on the Sunday.</summary>
    public static readonly string[] TalkParts = ["first", "second"];
    private static readonly string[] Ordered = ["talk", "youth"];

    public Task<DSMEnvelope<List<TalkDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<TalkDoc>>(nameof(TalksFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var rows = await uow.Talks.Query().Where(t => t.IsActive)
                .Select(t => new
                {
                    t,
                    MemberProxy = t.Member != null ? t.Member.Proxy : null,
                    TopicProxy = t.TalkTopic != null && t.TalkTopic.IsActive ? t.TalkTopic.Proxy : null,
                })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(r => new TalkDoc
            {
                Id = r.t.Proxy,
                MemberId = r.MemberProxy,
                Name = r.t.PersonName,
                Date = FacadeKit.Day(r.t.TalkDate),
                Kind = r.t.Kind,
                Part = r.t.Part,
                Topic = r.t.Topic,
                TopicId = r.TopicProxy,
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
            string? part = null;
            if (!string.IsNullOrWhiteSpace(doc.Part))
            {
                if (kind == "prayer") part = errors.OneOf(doc.Part, "part", "opening", Parts);
                else if (Ordered.Contains(kind)) part = errors.OneOf(doc.Part, "part", "first", TalkParts);
                else errors.AddError("part", "Only a prayer (opening or closing) or a talk (first or second) has a part.");
            }
            // Confirming a talk means choosing whether it is the first or the second one.
            if (status == "confirmed" && Ordered.Contains(kind) && part is null && !errors.GetErrors().ContainsKey("part"))
                errors.AddError("part", "A confirmed talk must say whether it is the first or the second talk.");
            var topic = errors.Text(doc.Topic, "topic", 200);
            var notes = errors.Text(doc.Notes, "notes", 2000);
            var memberId = await Lookups.MemberIdAsync(uow, errors, doc.MemberId, cancellationToken);
            int? topicId = null;
            if (!string.IsNullOrEmpty(doc.TopicId))
            {
                var found = await uow.TalkTopics.Query().Where(x => x.Proxy == doc.TopicId && x.IsActive)
                    .Select(x => new { x.TalkTopicID, x.Title }).FirstOrDefaultAsync(cancellationToken);
                if (found is null) errors.AddError("topicId", "That talk topic does not exist.");
                else
                {
                    topicId = found.TalkTopicID;
                    // Without a typed topic, the talk keeps the topic's title (the program and history show it).
                    topic ??= found.Title;
                }
            }
            Lookups.RequirePerson(errors, memberId, name);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            // One confirmed person per Sunday and part (UX_Talks_ConfirmedPart enforces it too).
            if (status == "confirmed" && part is not null && await uow.Talks.Query()
                    .AnyAsync(t => t.IsActive && t.Status == "confirmed" && t.TalkDate == date!.Value && t.Part == part && t.Proxy != id, cancellationToken))
                return envelope.Invalid("part", "Someone is already confirmed for that part on that Sunday.");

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
            row.Part = part;
            row.Topic = topic;
            row.TalkTopicId = topicId;
            row.Status = status;
            row.Notes = notes;

            try
            {
                await uow.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("UX_Talks_ConfirmedPart") == true)
            {
                return envelope.Invalid("part", "Someone is already confirmed for that part on that Sunday.");
            }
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

    public Task<DSMEnvelope<List<SpeakerSuggestionDto>>> SuggestionsAsync(int? excludeWithinMonths, int? limit, CancellationToken cancellationToken = default,
        string? kind = null) =>
        FacadeKit.Run<List<SpeakerSuggestionDto>>(nameof(TalksFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (excludeWithinMonths is < 0 or > 120) return envelope.Invalid("within", "within must be between 0 and 120 months.");
            if (limit is < 1 or > 1000) return envelope.Invalid("limit", "limit must be between 1 and 1000.");
            var prayers = kind switch
            {
                null or "" or "talk" => false,
                "prayer" => true,
                _ => (bool?)null,
            };
            if (prayers is null) return envelope.Invalid("kind", "kind must be talk or prayer.");

            var query = uow.SpeakerStats;
            if (excludeWithinMonths is { } months and > 0)
            {
                var cutoff = DateTime.Today.AddMonths(-months);
                query = prayers.Value
                    ? query.Where(s => s.LastPrayerDate == null || s.LastPrayerDate < cutoff)
                    : query.Where(s => s.LastTalkDate == null || s.LastTalkDate < cutoff);
            }

            var ordered = prayers.Value
                ? query.OrderBy(s => s.LastPrayerDate == null ? 0 : 1).ThenBy(s => s.LastPrayerDate).ThenBy(s => s.PrayersLast12Months)
                : query.OrderBy(s => s.LastTalkDate == null ? 0 : 1).ThenBy(s => s.LastTalkDate).ThenBy(s => s.TalksLast12Months);
            var rows = await ordered
                .ThenBy(s => s.MemberProxy)
                .Take(limit ?? 1000)
                .ToListAsync(cancellationToken);

            return envelope.Succeed(rows.Select(s => new SpeakerSuggestionDto(
                s.MemberProxy,
                FacadeKit.Day(s.LastTalkDate),
                s.TalksLast12Months ?? 0,
                FacadeKit.Day(s.LastPrayerDate),
                FacadeKit.Day(s.NextAssignedDate),
                s.PrayersLast12Months ?? 0,
                FacadeKit.Day(s.NextAssignedPrayerDate))).ToList());
        });
}
