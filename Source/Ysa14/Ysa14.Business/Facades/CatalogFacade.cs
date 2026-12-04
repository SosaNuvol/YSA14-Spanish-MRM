using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Models;
using Ysa14.Business.Dsm;
using Ysa14.Business.Models;
using Ysa14.Business.Security;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>One node of the calling catalog as the page sends it. The whole node is sent each time.</summary>
public sealed class CatalogNodeDoc
{
    /// <summary>The code of the group it sits in; empty for a top-level group (an organization).</summary>
    public string? Parent { get; set; }
    /// <summary>group or calling. Fixed once the node exists.</summary>
    public string? Type { get; set; }
    public string? NameEs { get; set; }
    public string? NameEn { get; set; }
    /// <summary>Order among its siblings. Empty puts a new node last.</summary>
    public int? Sort { get; set; }
    /// <summary>Callings only: how many people can hold it at once (1-50, default 1).</summary>
    public int? Seats { get; set; }
    /// <summary>Default true for a new node; unchanged when empty.</summary>
    public bool? Active { get; set; }
}

/// <summary>A node of the calling catalog. The page builds the tree (and each calling's path) from Parent.</summary>
public sealed record CatalogNodeDto(string Code, string? Parent, string Type, string NameEs, string NameEn, int Sort, int? Seats, bool Active);

/// <summary>
/// The calling catalog, one tree (YSA.CallingNodes): groups at any depth, callings as leaves; top-level groups are the
/// organizations. Everyone signed in reads the active nodes (no personal data); admins also see inactive ones and are
/// the only ones who can add, rename, move, reorder or deactivate. Nothing is deleted.
/// </summary>
public interface ICatalogFacade
{
    Task<DSMEnvelope<List<CatalogNodeDto>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> SaveAsync(string code, CatalogNodeDoc doc, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed partial class CatalogFacade(IUnitOfWork uow, ICurrentUser user) : ICatalogFacade
{
    public static readonly string[] Types = ["group", "calling"];

    [GeneratedRegex("^[a-z0-9_]{2,40}$")]
    private static partial Regex CodePattern();

    public Task<DSMEnvelope<List<CatalogNodeDto>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<CatalogNodeDto>>(nameof(CatalogFacade), async envelope =>
        {
            var all = user.CanManageCallings;
            var nodes = await uow.CallingNodes.Query().ToListAsync(cancellationToken);
            var byId = nodes.ToDictionary(n => n.CallingNodeID);

            // Admins see everything. Everyone else sees a node only when it and every group above it are active.
            bool Visible(CallingNode n)
            {
                if (all) return true;
                for (var x = n; ; x = byId[x.ParentId!.Value])
                {
                    if (!x.IsActive) return false;
                    if (x.ParentId is null || !byId.ContainsKey(x.ParentId.Value)) return true;
                }
            }

            return envelope.Succeed(nodes.Where(Visible)
                .OrderBy(n => n.SortOrder).ThenBy(n => n.NameEs)
                .Select(n => new CatalogNodeDto(n.Code,
                    n.ParentId is { } p && byId.TryGetValue(p, out var parent) ? parent.Code : null,
                    n.NodeType, n.NameEs, n.NameEn, n.SortOrder, n.Seats, n.IsActive))
                .ToList());
        });

    public Task<DSMEnvelope<bool>> SaveAsync(string code, CatalogNodeDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(CatalogFacade), async envelope =>
        {
            if (!user.CanManageCallings) return envelope.Forbidden();

            var errors = new ValidationErrorCollector();
            if (string.IsNullOrEmpty(code) || !CodePattern().IsMatch(code))
                errors.AddError("code", "code must be 2-40 lowercase letters, digits or _.");
            var nameEs = errors.Text(doc.NameEs, "nameEs", 150, required: true);
            var nameEn = errors.Text(doc.NameEn, "nameEn", 150, required: true);
            if (doc.Sort is < 0 or > 100000) errors.AddError("sort", "sort must be between 0 and 100000.");

            var row = await uow.CallingNodes.Query(asNoTracking: false).FirstOrDefaultAsync(n => n.Code == code, cancellationToken);
            var type = row?.NodeType ?? errors.OneOf(doc.Type, "type", "", Types);
            if (row is null && string.IsNullOrEmpty(doc.Type)) errors.AddError("type", "type is required (group or calling).");
            if (row is not null && !string.IsNullOrEmpty(doc.Type) && doc.Type != row.NodeType)
                errors.AddError("type", "A group cannot become a calling, or the other way round.");

            if (type == "calling" && doc.Seats is < 1 or > 50) errors.AddError("seats", "seats must be between 1 and 50.");
            if (type == "group" && doc.Seats is not null) errors.AddError("seats", "Only a calling has seats.");

            // The parent must be a group, and a node cannot move under itself.
            int? parentId = null;
            if (!string.IsNullOrWhiteSpace(doc.Parent))
            {
                var parent = await uow.CallingNodes.Query().Where(n => n.Code == doc.Parent)
                    .Select(n => new { n.CallingNodeID, n.NodeType }).FirstOrDefaultAsync(cancellationToken);
                if (parent is null) errors.AddError("parent", "That group does not exist.");
                else if (parent.NodeType != "group") errors.AddError("parent", "A calling cannot have anything under it.");
                else
                {
                    parentId = parent.CallingNodeID;
                    if (row is not null && await IsUnderAsync(parentId.Value, row.CallingNodeID, cancellationToken))
                        errors.AddError("parent", "A group cannot move inside itself.");
                }
            }
            else if (type == "calling")
            {
                errors.AddError("parent", "A calling must be inside a group.");
            }
            if (errors.HasErrors()) return envelope.Invalid(errors);

            if (row is null)
            {
                var last = await uow.CallingNodes.Query().Where(n => n.ParentId == parentId)
                    .Select(n => (int?)n.SortOrder).MaxAsync(cancellationToken);
                row = new CallingNode { Code = code, NodeType = type, SortOrder = (last ?? 0) + 10 };
                await uow.CallingNodes.AddAsync(row, cancellationToken);
            }
            row.ParentId = parentId;
            row.NameEs = nameEs!;
            row.NameEn = nameEn!;
            row.Seats = type == "calling" ? doc.Seats ?? row.Seats ?? 1 : null;
            if (doc.Sort is { } sort) row.SortOrder = sort;
            if (doc.Active is { } active) row.IsActive = active;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    /// <summary>True when <paramref name="nodeId"/> is <paramref name="ancestorId"/> or sits somewhere under it.</summary>
    private async Task<bool> IsUnderAsync(int nodeId, int ancestorId, CancellationToken ct)
    {
        int? current = nodeId;
        for (var depth = 0; current is { } id && depth < 100; depth++)
        {
            if (id == ancestorId) return true;
            current = await uow.CallingNodes.Query().Where(n => n.CallingNodeID == id).Select(n => n.ParentId).FirstOrDefaultAsync(ct);
        }
        return false;
    }
}
