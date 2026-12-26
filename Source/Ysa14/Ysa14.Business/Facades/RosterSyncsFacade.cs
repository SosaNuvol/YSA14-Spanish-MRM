using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Security;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>One roster sync (YSA.RosterSyncs): when, from where, and how many members each kind of change touched.</summary>
public sealed class RosterSyncDoc
{
    public string Id { get; set; } = "";
    /// <summary>When it ran (Unix ms).</summary>
    public long Date { get; set; }
    /// <summary>ROSTER (a roster JSON) or LCR (LCR custom reports).</summary>
    public string Source { get; set; } = "";
    /// <summary>The report files' names, comma separated.</summary>
    public string? Files { get; set; }
    public string? RunBy { get; set; }
    public int Rows { get; set; }
    public int Inserted { get; set; }
    public int Updated { get; set; }
    public int Filled { get; set; }
    public int Unchanged { get; set; }
    public int NotInFile { get; set; }
    /// <summary>Only in <see cref="IRosterSyncsFacade.GetAsync"/>: what changed, member by member.</summary>
    public List<RosterSyncChangeDoc>? Changes { get; set; }
}

/// <summary>One change of a sync (YSA.RosterSyncChanges).</summary>
public sealed class RosterSyncChangeDoc
{
    /// <summary>The member's id (YSME proxy).</summary>
    public string MemberId { get; set; } = "";
    /// <summary>The member's name as it is now.</summary>
    public string Name { get; set; } = "";
    /// <summary>False when the member has been deactivated since.</summary>
    public bool Active { get; set; }
    /// <summary>added, updated, filled or missing.</summary>
    public string Kind { get; set; } = "";
    /// <summary>updated: GivenNames, Surnames, Gender, Age. filled: Phone, Email, PreferredName, BirthDate, Address.</summary>
    public string? Field { get; set; }
    public string? From { get; set; }
    public string? To { get; set; }
}

/// <summary>
/// The history of roster syncs, written by Import-Roster.ps1 and Import-LcrReports.ps1 (never by the API). Admins
/// only: the old and new values can be phones, emails, birth dates and addresses, which only admins see.
/// </summary>
public interface IRosterSyncsFacade
{
    /// <summary>The latest syncs, newest first, with their counts.</summary>
    Task<DSMEnvelope<List<RosterSyncDoc>>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>One sync with every change it made.</summary>
    Task<DSMEnvelope<RosterSyncDoc>> GetAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class RosterSyncsFacade(IUnitOfWork uow, ICurrentUser user) : IRosterSyncsFacade
{
    /// <summary>How many syncs the list returns.</summary>
    public const int ListMax = 100;

    public Task<DSMEnvelope<List<RosterSyncDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<RosterSyncDoc>>(nameof(RosterSyncsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var rows = await uow.RosterSyncs.Query()
                .Where(s => s.IsActive)
                .OrderByDescending(s => s.CreatedDate).ThenByDescending(s => s.RosterSyncID)
                .Take(ListMax)
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(ToDoc).ToList());
        });

    public Task<DSMEnvelope<RosterSyncDoc>> GetAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<RosterSyncDoc>(nameof(RosterSyncsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.RosterSync)) return envelope.Invalid("id", "Not a roster sync id.");

            var sync = await uow.RosterSyncs.Query().FirstOrDefaultAsync(s => s.Proxy == id && s.IsActive, cancellationToken);
            if (sync is null) return envelope.NotFound("Roster sync");

            var changes = await (
                from c in uow.RosterSyncChanges.Query()
                join m in uow.Members.Query() on c.MemberId equals m.MemberID
                where c.RosterSyncId == sync.RosterSyncID && c.IsActive
                orderby m.Surnames, m.GivenNames, c.RosterSyncChangeID
                select new
                {
                    m.Proxy, m.GivenNames, m.Surnames, m.PreferredName, m.IsActive,
                    c.ChangeType, c.FieldName, c.OldValue, c.NewValue,
                }).ToListAsync(cancellationToken);

            var doc = ToDoc(sync);
            doc.Changes = changes.Select(c => new RosterSyncChangeDoc
            {
                MemberId = c.Proxy,
                Name = $"{(string.IsNullOrWhiteSpace(c.PreferredName) ? c.GivenNames : c.PreferredName)} {c.Surnames}".Trim(),
                Active = c.IsActive,
                Kind = c.ChangeType,
                Field = c.FieldName,
                From = c.OldValue,
                To = c.NewValue,
            }).ToList();
            return envelope.Succeed(doc);
        });

    private static RosterSyncDoc ToDoc(Data.Models.YSA.RosterSync s) => new()
    {
        Id = s.Proxy,
        Date = FacadeKit.Ms(s.CreatedDate),
        Source = s.Source,
        Files = s.Files,
        RunBy = s.RunBy,
        Rows = s.RowsInFile,
        Inserted = s.Inserted,
        Updated = s.Updated,
        Filled = s.ContactsFilled,
        Unchanged = s.Unchanged,
        NotInFile = s.NotInFile,
    };
}
