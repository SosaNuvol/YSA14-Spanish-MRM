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

/// <summary>Meeting agendas (YSA.Agendas with AgendaItems and AgendaActions). Admins only.</summary>
public interface IAgendasFacade
{
    Task<DSMEnvelope<List<AgendaDoc>>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Create or update an agenda with its topics and assignments. The page saves while someone types, so the
    /// children are updated in place by position instead of being replaced.
    /// </summary>
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, AgendaDoc doc, CancellationToken cancellationToken = default);

    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class AgendasFacade(IUnitOfWork uow, ICurrentUser user) : IAgendasFacade
{
    private const int MaxChildren = 100;

    public Task<DSMEnvelope<List<AgendaDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<AgendaDoc>>(nameof(AgendasFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();

            var agendas = await uow.Agendas.Query().Where(a => a.IsActive).ToListAsync(cancellationToken);
            var ids = agendas.Select(a => a.AgendaID).ToList();
            var items = await uow.AgendaItems.Query().Where(i => i.IsActive && ids.Contains(i.AgendaId))
                .OrderBy(i => i.SortOrder).ToListAsync(cancellationToken);
            var actions = await uow.AgendaActions.Query().Where(a => a.IsActive && ids.Contains(a.AgendaId))
                .OrderBy(a => a.SortOrder).ToListAsync(cancellationToken);
            var itemsBy = items.ToLookup(i => i.AgendaId);
            var actionsBy = actions.ToLookup(a => a.AgendaId);

            return envelope.Succeed(agendas.Select(a => new AgendaDoc
            {
                Id = a.Proxy,
                Type = a.MeetingType,
                Date = FacadeKit.Day(a.MeetingDate),
                Presiding = a.Presiding,
                Conducting = a.Conducting,
                Attend = a.Attending,
                Op = a.OpeningPrayer,
                Cp = a.ClosingPrayer,
                Items = itemsBy[a.AgendaID].Select(i => new AgendaItemDoc { T = i.Title, N = i.Notes }).ToList(),
                Actions = actionsBy[a.AgendaID].Select(x => new AgendaActionDoc { T = x.Task, Who = x.AssignedTo, Done = x.IsDone }).ToList(),
                Created = FacadeKit.Ms(a.CreatedDate),
                Updated = FacadeKit.Ms(a.ModifiedDate),
            }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, AgendaDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(AgendasFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.Agenda)) return envelope.Invalid("id", "Not an agenda id.");

            var errors = new ValidationErrorCollector();
            var type = errors.OneOf(doc.Type, "type", "bishopric", Stages.MeetingTypes);
            var date = errors.Date(doc.Date, "date");
            if (date is null && !errors.HasErrors()) errors.AddError("date", "date is required.");
            var presiding = errors.Text(doc.Presiding, "presiding", 150);
            var conducting = errors.Text(doc.Conducting, "conducting", 150);
            var attend = errors.Text(doc.Attend, "attend", 500);
            var op = errors.Text(doc.Op, "op", 150);
            var cp = errors.Text(doc.Cp, "cp", 150);
            var items = doc.Items ?? [];
            var actions = doc.Actions ?? [];
            if (items.Count > MaxChildren) errors.AddError("items", $"At most {MaxChildren} topics.");
            if (actions.Count > MaxChildren) errors.AddError("actions", $"At most {MaxChildren} assignments.");
            var itemRows = items.Select((i, n) => (Title: errors.Text(i.T, $"items[{n}].t", 300) ?? "",
                Notes: errors.Text(i.N, $"items[{n}].n", 4000))).ToList();
            var actionRows = actions.Select((a, n) => (Task: errors.Text(a.T, $"actions[{n}].t", 300) ?? "",
                Who: errors.Text(a.Who, $"actions[{n}].who", 150), Done: a.Done ?? false)).ToList();
            if (errors.HasErrors()) return envelope.Invalid(errors);

            await uow.BeginTransactionAsync(cancellationToken);
            try
            {
                var agenda = await uow.Agendas.Query(asNoTracking: false).FirstOrDefaultAsync(a => a.Proxy == id, cancellationToken);
                if (agenda is null)
                {
                    agenda = new Agenda { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                    await uow.Agendas.AddAsync(agenda, cancellationToken);
                }
                else if (!agenda.IsActive)
                {
                    await uow.RollbackTransactionAsync(cancellationToken);
                    return envelope.NotFound("Agenda");
                }

                agenda.MeetingType = type;
                agenda.MeetingDate = date!.Value;
                agenda.Presiding = presiding;
                agenda.Conducting = conducting;
                agenda.Attending = attend;
                agenda.OpeningPrayer = op;
                agenda.ClosingPrayer = cp;
                await uow.SaveChangesAsync(cancellationToken);

                // Children: update by position, add new positions, deactivate the rest.
                var oldItems = await uow.AgendaItems.Query(asNoTracking: false)
                    .Where(i => i.AgendaId == agenda.AgendaID && i.IsActive).OrderBy(i => i.SortOrder).ToListAsync(cancellationToken);
                for (var n = 0; n < itemRows.Count; n++)
                {
                    var row = n < oldItems.Count ? oldItems[n] : null;
                    if (row is null)
                    {
                        row = new AgendaItem { AgendaId = agenda.AgendaID };
                        await uow.AgendaItems.AddAsync(row, cancellationToken);
                    }
                    row.SortOrder = n + 1;
                    row.Title = itemRows[n].Title;
                    row.Notes = itemRows[n].Notes;
                }
                foreach (var extra in oldItems.Skip(itemRows.Count)) extra.IsActive = false;

                var oldActions = await uow.AgendaActions.Query(asNoTracking: false)
                    .Where(a => a.AgendaId == agenda.AgendaID && a.IsActive).OrderBy(a => a.SortOrder).ToListAsync(cancellationToken);
                for (var n = 0; n < actionRows.Count; n++)
                {
                    var row = n < oldActions.Count ? oldActions[n] : null;
                    if (row is null)
                    {
                        row = new AgendaAction { AgendaId = agenda.AgendaID };
                        await uow.AgendaActions.AddAsync(row, cancellationToken);
                    }
                    row.SortOrder = n + 1;
                    row.Task = actionRows[n].Task;
                    row.AssignedTo = actionRows[n].Who;
                    row.IsDone = actionRows[n].Done;
                }
                foreach (var extra in oldActions.Skip(actionRows.Count)) extra.IsActive = false;

                await uow.SaveChangesAsync(cancellationToken);
                await uow.CommitTransactionAsync(cancellationToken);
                return envelope.Succeed(new SavedDto(agenda.Proxy, FacadeKit.Ms(agenda.ModifiedDate)));
            }
            catch
            {
                await uow.RollbackTransactionAsync(cancellationToken);
                throw;
            }
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(AgendasFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var agenda = await uow.Agendas.Query(asNoTracking: false).FirstOrDefaultAsync(a => a.Proxy == id && a.IsActive, cancellationToken);
            if (agenda is null) return envelope.NotFound("Agenda");
            agenda.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}
