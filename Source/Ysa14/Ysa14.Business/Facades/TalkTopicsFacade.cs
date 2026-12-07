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

/// <summary>A talk topic (YSA.TalkTopics): a title and a longer description, plain text with links.</summary>
public sealed class TalkTopicDoc
{
    public string Id { get; set; } = "";
    public string? Title { get; set; }
    /// <summary>
    /// Plain text with line breaks and http(s) links. Never HTML: the page escapes it and only turns the links into
    /// clickable links.
    /// </summary>
    public string? Description { get; set; }
    public long? Updated { get; set; }
}

/// <summary>Talk topics for the talk tracker. Admins only, like the talks themselves.</summary>
public interface ITalkTopicsFacade
{
    Task<DSMEnvelope<List<TalkTopicDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, TalkTopicDoc doc, CancellationToken cancellationToken = default);

    /// <summary>Deactivates the topic. Talks that had it keep its title (YSA.Talks.Topic) and lose the link.</summary>
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class TalkTopicsFacade(IUnitOfWork uow, ICurrentUser user) : ITalkTopicsFacade
{
    public const int TitleMax = 200;
    public const int DescriptionMax = 4000;

    public Task<DSMEnvelope<List<TalkTopicDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<TalkTopicDoc>>(nameof(TalkTopicsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var rows = await uow.TalkTopics.Query().Where(t => t.IsActive).OrderBy(t => t.Title).ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(t => new TalkTopicDoc
            {
                Id = t.Proxy,
                Title = t.Title,
                Description = t.Description,
                Updated = FacadeKit.Ms(t.ModifiedDate),
            }).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, TalkTopicDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(TalkTopicsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.TalkTopic)) return envelope.Invalid("id", "Not a talk topic id.");

            var errors = new ValidationErrorCollector();
            var title = errors.Text(doc.Title, "title", TitleMax, required: true);
            // Keep the description's line breaks; only trim the ends.
            var description = errors.Text(doc.Description?.Replace("\r\n", "\n"), "description", DescriptionMax);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.TalkTopics.Query(asNoTracking: false).FirstOrDefaultAsync(t => t.Proxy == id, cancellationToken);
            if (row is null)
            {
                row = new TalkTopic { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.TalkTopics.AddAsync(row, cancellationToken);
            }
            else if (!row.IsActive)
            {
                return envelope.NotFound("Talk topic");
            }

            row.Title = title!;
            row.Description = description;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(TalkTopicsFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var row = await uow.TalkTopics.Query(asNoTracking: false).FirstOrDefaultAsync(t => t.Proxy == id && t.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Talk topic");
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}
