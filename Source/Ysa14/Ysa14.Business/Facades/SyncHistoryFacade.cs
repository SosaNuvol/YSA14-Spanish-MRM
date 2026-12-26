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

/// <summary>One change in a sync, as the page sends it and reads it back.</summary>
public sealed class SyncChangeDoc
{
    /// <summary>member, calling or catalog.</summary>
    public string? Entity { get; set; }
    /// <summary>added, updated, completed, released, deactivated, missing (not in the file, left active) or catalog.</summary>
    public string? Action { get; set; }
    /// <summary>The proxy of the member or calling, or the catalog code.</summary>
    public string? Target { get; set; }
    /// <summary>What to show: the person and the calling.</summary>
    public string? Label { get; set; }
    /// <summary>Which fields changed, from what to what.</summary>
    public string? Details { get; set; }
}

/// <summary>A sync the page records after applying it: where it came from and its changes.</summary>
public sealed class SyncRunDoc
{
    /// <summary>lcr-callings (the Sincronizar con LCR screen). The scripts write lcr-members and roster runs directly.</summary>
    public string? Source { get; set; }
    public string? Notes { get; set; }
    public List<SyncChangeDoc>? Changes { get; set; }
}

/// <summary>A sync in the history list: who, when, and how many changes of each action.</summary>
public sealed record SyncRunDto(string Id, string Source, string? By, long At, string? Notes, int Total, Dictionary<string, int> Counts,
    List<SyncChangeDoc>? Changes = null);

/// <summary>
/// The sync history (YSA.SyncRuns, YSA.SyncChanges): what each sync with LCR, or roster import, added, changed, released
/// or deactivated. The callings sync screen records its runs here; Import-Roster.ps1 (and Import-LcrReports.ps1 through
/// it) writes its own straight to the database. It names members, so only SuperAdmin and Admin read it.
/// </summary>
public interface ISyncHistoryFacade
{
    /// <summary>The latest 50 runs, newest first, with counts per action.</summary>
    Task<DSMEnvelope<List<SyncRunDto>>> ListAsync(CancellationToken cancellationToken = default);
    /// <summary>One run with all its changes.</summary>
    Task<DSMEnvelope<SyncRunDto>> GetAsync(string id, CancellationToken cancellationToken = default);
    /// <summary>Records a run and its changes. A run is written once; it is never changed afterwards.</summary>
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, SyncRunDoc doc, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class SyncHistoryFacade(IUnitOfWork uow, ICurrentUser user) : ISyncHistoryFacade
{
    public static readonly string[] Sources = ["lcr-callings", "lcr-members", "roster"];
    public static readonly string[] Entities = ["member", "calling", "catalog"];
    public static readonly string[] Actions = ["added", "updated", "completed", "released", "deactivated", "missing", "catalog"];
    private const int MaxChanges = 2000;

    public Task<DSMEnvelope<List<SyncRunDto>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<SyncRunDto>>(nameof(SyncHistoryFacade), async envelope =>
        {
            if (!user.CanManageCallings) return envelope.Forbidden();
            var runs = await uow.SyncRuns.Query().Where(r => r.IsActive)
                .OrderByDescending(r => r.RunDate).Take(50).ToListAsync(cancellationToken);
            var ids = runs.Select(r => r.SyncRunID).ToList();
            var counts = await uow.SyncChanges.Query().Where(c => ids.Contains(c.SyncRunId) && c.IsActive)
                .GroupBy(c => new { c.SyncRunId, c.Action })
                .Select(g => new { g.Key.SyncRunId, g.Key.Action, N = g.Count() })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(runs.Select(r =>
            {
                var mine = counts.Where(c => c.SyncRunId == r.SyncRunID).ToDictionary(c => c.Action, c => c.N);
                return new SyncRunDto(r.Proxy, r.Source, r.RunBy, FacadeKit.Ms(r.RunDate), r.Notes, mine.Values.Sum(), mine);
            }).ToList());
        });

    public Task<DSMEnvelope<SyncRunDto>> GetAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SyncRunDto>(nameof(SyncHistoryFacade), async envelope =>
        {
            if (!user.CanManageCallings) return envelope.Forbidden();
            var run = await uow.SyncRuns.Query().FirstOrDefaultAsync(r => r.Proxy == id && r.IsActive, cancellationToken);
            if (run is null) return envelope.NotFound("Sync");
            var changes = await uow.SyncChanges.Query().Where(c => c.SyncRunId == run.SyncRunID && c.IsActive)
                .OrderBy(c => c.SyncChangeID).ToListAsync(cancellationToken);
            var counts = changes.GroupBy(c => c.Action).ToDictionary(g => g.Key, g => g.Count());
            return envelope.Succeed(new SyncRunDto(run.Proxy, run.Source, run.RunBy, FacadeKit.Ms(run.RunDate), run.Notes, changes.Count, counts,
                changes.Select(c => new SyncChangeDoc { Entity = c.Entity, Action = c.Action, Target = c.TargetProxy, Label = c.Label, Details = c.Details }).ToList()));
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, SyncRunDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(SyncHistoryFacade), async envelope =>
        {
            if (!user.CanManageCallings) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.SyncRun)) return envelope.Invalid("id", "Not a sync id.");

            var errors = new ValidationErrorCollector();
            var source = errors.OneOf(doc.Source, "source", "", Sources);
            if (string.IsNullOrEmpty(doc.Source)) errors.AddError("source", "source is required.");
            var notes = errors.Text(doc.Notes, "notes", 1000);
            var list = doc.Changes ?? [];
            if (list.Count == 0) errors.AddError("changes", "A sync needs at least one change.");
            if (list.Count > MaxChanges) errors.AddError("changes", $"At most {MaxChanges} changes.");
            var rows = new List<SyncChange>();
            for (var i = 0; i < list.Count && i < MaxChanges; i++)
            {
                var c = list[i];
                var at = $"changes[{i}]";
                var entity = errors.OneOf(c.Entity, at + ".entity", "", Entities);
                var action = errors.OneOf(c.Action, at + ".action", "", Actions);
                if (string.IsNullOrEmpty(c.Entity) || string.IsNullOrEmpty(c.Action)) errors.AddError(at, "entity and action are required.");
                var target = errors.Text(c.Target, at + ".target", 100);
                var label = errors.Text(c.Label, at + ".label", 300, required: true);
                var details = errors.Text(c.Details, at + ".details", 2000);
                rows.Add(new SyncChange { Entity = entity, Action = action, TargetProxy = target, Label = label ?? "", Details = details });
            }
            if (errors.HasErrors()) return envelope.Invalid(errors);

            if (await uow.SyncRuns.Query().AnyAsync(r => r.Proxy == id, cancellationToken))
                return envelope.Invalid("id", "That sync is already recorded.");

            var run = new SyncRun
            {
                Proxy = id,
                PartKey = ProxyIds.PartKeyOf(id),
                Source = source,
                RunBy = string.IsNullOrWhiteSpace(user.Email) ? null : user.Email,
                RunDate = DateTimeOffset.UtcNow,
                Notes = notes,
            };
            await uow.SyncRuns.AddAsync(run, cancellationToken);
            foreach (var r in rows)
            {
                r.SyncRun = run;
                await uow.SyncChanges.AddAsync(r, cancellationToken);
            }
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(run.Proxy, FacadeKit.Ms(run.ModifiedDate)));
        });
}
