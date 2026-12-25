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

/// <summary>A message from the bishopric to the ward (YSA.BishopricMessages).</summary>
public sealed class BishopricMessageDoc
{
    public string Id { get; set; } = "";
    /// <summary>"Mensaje de Navidad", "Mensaje de Pascua", ...: also the title of the link's preview card.</summary>
    public string? Title { get; set; }
    /// <summary>Markdown (headings, bold, italics, lists, quotes, http(s) links, emoji). Never HTML.</summary>
    public string? Body { get; set; }
    /// <summary>Who signs it. Empty: "El obispado del Barrio YSA 14".</summary>
    public string? Signature { get; set; }
    /// <summary>The optional English version's title. Title and Body are the Spanish one. Both English fields or neither.</summary>
    public string? TitleEn { get; set; }
    /// <summary>The optional English version's text (Markdown, like Body).</summary>
    public string? BodyEn { get; set; }
    /// <summary>draft (the bishopric only) or published (the ward reads it and its link works).</summary>
    public string? Status { get; set; }
    /// <summary>Read only: when it was published (Unix ms).</summary>
    public long? Published { get; set; }
    /// <summary>Read only, the bishopric only: who published it (email).</summary>
    public string? PublishedBy { get; set; }
    /// <summary>Read only: the key of the message's public link, /mensaje/{key}. Only while published.</summary>
    public string? ShareKey { get; set; }
    /// <summary>Read only, the bishopric only: how it was last sent (whatsapp, sms, email; comma separated).</summary>
    public string? SentVia { get; set; }
    /// <summary>Read only, the bishopric only: when it was last sent (Unix ms).</summary>
    public long? Sent { get; set; }
    public long? Updated { get; set; }
}

/// <summary>How the bishopric sent a message: whatsapp, sms or email.</summary>
public sealed class BishopricMessageSentDoc
{
    public string? Via { get; set; }
}

/// <summary>Who the ward's messages go to by email and text message: the active members' emails and phones.</summary>
public sealed record BishopricRecipientsDto(List<string> Emails, List<string> Phones);

/// <summary>A published message as the public link shows it (/mensaje/{key}): no ids, no emails.</summary>
public sealed record PublicBishopricMessageDto(string Title, string Body, string? Signature, long? Published, string? TitleEn = null, string? BodyEn = null);

/// <summary>
/// Bishopric messages: the bishopric (SuperAdmin) writes, publishes, sends and deletes them. Everyone signed in reads
/// the published ones (Mensajes tab). Anyone with a published message's link reads that one message
/// (<see cref="GetPublicAsync"/>, through the Worker only). Nothing is sent from the server: the page opens the
/// bishopric's own WhatsApp, Messages or mail app and then records it with <see cref="MarkSentAsync"/>.
/// </summary>
public interface IBishopricMessagesFacade
{
    Task<DSMEnvelope<List<BishopricMessageDoc>>> ListAsync(CancellationToken cancellationToken = default);
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, BishopricMessageDoc doc, CancellationToken cancellationToken = default);
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Records that the bishopric sent it (whatsapp, sms or email). A draft is published first, so its link works.</summary>
    Task<DSMEnvelope<BishopricMessageDoc>> MarkSentAsync(string id, BishopricMessageSentDoc doc, CancellationToken cancellationToken = default);

    /// <summary>Gives the message a new link key: the old link stops working (for a link shared by mistake).</summary>
    Task<DSMEnvelope<BishopricMessageDoc>> NewLinkAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>The active members' emails and phones, for sending by email (BCC) or text message.</summary>
    Task<DSMEnvelope<BishopricRecipientsDto>> RecipientsAsync(CancellationToken cancellationToken = default);

    /// <summary>One published message by its link key, for the public page. Drafts and deleted messages are "not found".</summary>
    Task<DSMEnvelope<PublicBishopricMessageDto>> GetPublicAsync(string key, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class BishopricMessagesFacade(IUnitOfWork uow, ICurrentUser user) : IBishopricMessagesFacade
{
    public const string Draft = "draft";
    public const string Published = "published";
    public static readonly string[] Statuses = [Draft, Published];
    public static readonly string[] Channels = ["whatsapp", "sms", "email"];

    public const int TitleMax = 200;
    /// <summary>WhatsApp takes up to 65,536 characters; a long Christmas message is a few thousand.</summary>
    public const int BodyMax = 20000;
    public const int SignatureMax = 150;

    public Task<DSMEnvelope<List<BishopricMessageDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<BishopricMessageDoc>>(nameof(BishopricMessagesFacade), async envelope =>
        {
            var query = uow.BishopricMessages.Query().Where(m => m.IsActive);
            // The ward reads what the bishopric published; drafts and how it was sent are the bishopric's.
            if (!user.IsSuperAdmin) query = query.Where(m => m.Status == Published);
            var rows = await query.OrderByDescending(m => m.PublishedDate ?? m.ModifiedDate).ToListAsync(cancellationToken);
            return envelope.Succeed(rows.Select(ToDoc).ToList());
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, BishopricMessageDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(BishopricMessagesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.BishopricMessage)) return envelope.Invalid("id", "Not a bishopric message id.");

            var errors = new ValidationErrorCollector();
            var title = errors.Text(doc.Title, "title", TitleMax, required: true);
            // Keep the body's line breaks and indentation; only trim the ends.
            var body = errors.Text(doc.Body?.Replace("\r\n", "\n"), "body", BodyMax, required: true);
            var signature = errors.Text(doc.Signature, "signature", SignatureMax);
            var titleEn = errors.Text(doc.TitleEn, "titleEn", TitleMax);
            var bodyEn = errors.Text(doc.BodyEn?.Replace("\r\n", "\n"), "bodyEn", BodyMax);
            // The English version is optional, but whole: a title and a text, or neither.
            if (titleEn is null && bodyEn is not null) errors.AddError("titleEn", "titleEn is required with bodyEn.");
            if (bodyEn is null && titleEn is not null) errors.AddError("bodyEn", "bodyEn is required with titleEn.");
            var status = errors.OneOf(doc.Status, "status", Draft, Statuses);
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.BishopricMessages.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id, cancellationToken);
            if (row is null)
            {
                row = new BishopricMessage { Proxy = id, PartKey = ProxyIds.PartKeyOf(id), ShareKey = Guid.NewGuid(), Status = Draft };
                await uow.BishopricMessages.AddAsync(row, cancellationToken);
            }
            else if (!row.IsActive)
            {
                return envelope.NotFound("Bishopric message");
            }

            row.Title = title!;
            row.Body = body!;
            row.Signature = signature;
            row.TitleEn = titleEn;
            row.BodyEn = bodyEn;
            SetStatus(row, status!);

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(row.Proxy, FacadeKit.Ms(row.ModifiedDate)));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(BishopricMessagesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            var row = await uow.BishopricMessages.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id && m.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Bishopric message");
            // Its link stops working with it.
            row.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    public Task<DSMEnvelope<BishopricMessageDoc>> MarkSentAsync(string id, BishopricMessageSentDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<BishopricMessageDoc>(nameof(BishopricMessagesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            var errors = new ValidationErrorCollector();
            var via = errors.OneOf(doc.Via, "via", "", Channels);
            if (string.IsNullOrEmpty(via) && !errors.HasErrors()) errors.AddError("via", "via is required.");
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var row = await uow.BishopricMessages.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id && m.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Bishopric message");

            SetStatus(row, Published);
            var channels = (row.SentVia ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            if (!channels.Contains(via!)) channels.Add(via!);
            row.SentVia = string.Join(",", Channels.Where(channels.Contains));
            row.SentDate = DateTimeOffset.Now;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(ToDoc(row));
        });

    public Task<DSMEnvelope<BishopricMessageDoc>> NewLinkAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<BishopricMessageDoc>(nameof(BishopricMessagesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            var row = await uow.BishopricMessages.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id && m.IsActive, cancellationToken);
            if (row is null) return envelope.NotFound("Bishopric message");
            row.ShareKey = Guid.NewGuid();
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(ToDoc(row));
        });

    public Task<DSMEnvelope<BishopricRecipientsDto>> RecipientsAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<BishopricRecipientsDto>(nameof(BishopricMessagesFacade), async envelope =>
        {
            if (!user.IsSuperAdmin) return envelope.Forbidden();
            var rows = await uow.Members.Query().Where(m => m.IsActive)
                .Select(m => new { m.Email, m.Phone, m.PhoneE164 }).ToListAsync(cancellationToken);
            var emails = rows.Select(r => r.Email?.Trim()).Where(e => !string.IsNullOrEmpty(e) && e.Contains('@'))
                .Select(e => e!).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(e => e, StringComparer.OrdinalIgnoreCase).ToList();
            var phones = rows.Select(r => Phone(r.PhoneE164 ?? r.Phone)).Where(p => p is not null)
                .Select(p => p!).Distinct().OrderBy(p => p).ToList();
            return envelope.Succeed(new BishopricRecipientsDto(emails, phones));
        });

    public Task<DSMEnvelope<PublicBishopricMessageDto>> GetPublicAsync(string key, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PublicBishopricMessageDto>(nameof(BishopricMessagesFacade), async envelope =>
        {
            if (!Guid.TryParse(key, out var shareKey)) return envelope.NotFound("Message");
            var row = await uow.BishopricMessages.Query()
                .FirstOrDefaultAsync(m => m.ShareKey == shareKey && m.IsActive && m.Status == Published, cancellationToken);
            if (row is null) return envelope.NotFound("Message");
            return envelope.Succeed(new PublicBishopricMessageDto(row.Title, row.Body, row.Signature, Ms(row.PublishedDate), row.TitleEn, row.BodyEn));
        });

    private void SetStatus(BishopricMessage row, string status)
    {
        if (status == Published && row.Status != Published)
        {
            row.PublishedDate = DateTimeOffset.Now;
            row.PublishedBy = user.Email;
        }
        row.Status = status;
    }

    private BishopricMessageDoc ToDoc(BishopricMessage m)
    {
        var bishopric = user.IsSuperAdmin;
        return new BishopricMessageDoc
        {
            Id = m.Proxy,
            Title = m.Title,
            Body = m.Body,
            Signature = m.Signature,
            TitleEn = m.TitleEn,
            BodyEn = m.BodyEn,
            Status = m.Status,
            Published = Ms(m.PublishedDate),
            PublishedBy = bishopric ? m.PublishedBy : null,
            ShareKey = m.Status == Published ? m.ShareKey.ToString() : null,
            SentVia = bishopric ? m.SentVia : null,
            Sent = bishopric ? Ms(m.SentDate) : null,
            Updated = FacadeKit.Ms(m.ModifiedDate),
        };
    }

    private static long? Ms(DateTimeOffset? d) => d is { } v ? FacadeKit.Ms(v) : null;

    /// <summary>A phone for a text message: digits with a leading + kept; null when it has fewer than 7 digits.</summary>
    public static string? Phone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var t = raw.Trim();
        var digits = new string(t.Where(char.IsDigit).ToArray());
        if (digits.Length < 7) return null;
        return (t.StartsWith('+') ? "+" : "") + digits;
    }
}
