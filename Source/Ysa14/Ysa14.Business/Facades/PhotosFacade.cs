using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using Ysa14.Business.Dsm;
using Ysa14.Business.Helpers;
using Ysa14.Business.Models;
using Ysa14.Business.Security;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>Member photos and event flyers, stored in YSA.Photos as bytes with a SHA-256 hash.</summary>
public interface IPhotosFacade
{
    /// <summary>
    /// Store a photo (admins only: Leaders upload event flyers). The browser resizes it to about 480px first. Putting it
    /// on a member is limited to the bishopric and the secretaries by <see cref="MembersFacade.SaveAsync"/>.
    /// </summary>
    Task<DSMEnvelope<PhotoDto>> UploadAsync(byte[] content, string? contentType, CancellationToken cancellationToken = default);

    /// <summary>A photo's bytes. Members can only fetch photos shown in the ward directory and flyers of approved events.</summary>
    Task<DSMEnvelope<PhotoContent>> GetAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove a photo (admins only): unlinks it from its member (or the events it is the flyer of) and deletes the bytes.
    /// A member's photo: only the bishopric and the secretaries.
    /// </summary>
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class PhotosFacade(IUnitOfWork uow, ICurrentUser user) : IPhotosFacade
{
    public const int MaxBytes = 5 * 1024 * 1024;

    public Task<DSMEnvelope<PhotoDto>> UploadAsync(byte[] content, string? contentType, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PhotoDto>(nameof(PhotosFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (content.Length == 0) return envelope.Invalid("file", "The photo is empty.");
            if (content.Length > MaxBytes) return envelope.Invalid("file", "The photo is larger than 5 MB.");

            // Trust the bytes, not the header: only real JPEG, PNG, WebP or GIF images are stored.
            var sniffed = SniffImageType(content);
            if (sniffed is null) return envelope.Invalid("file", "Only JPEG, PNG, WebP or GIF images.");
            if (contentType is not null && !string.Equals(contentType.Split(';')[0].Trim(), sniffed, StringComparison.OrdinalIgnoreCase))
                return envelope.Invalid("file", "The file type does not match its content.");

            var proxy = ProxyIds.New(ProxyIds.Photo);
            var photo = new Photo
            {
                Proxy = proxy,
                PartKey = ProxyIds.PartKeyOf(proxy),
                ContentType = sniffed,
                SizeBytes = content.Length,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(content)),
                Content = content,
            };
            await uow.Photos.AddAsync(photo, cancellationToken);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new PhotoDto(proxy, "/api/photos/" + proxy, content.Length, sniffed));
        });

    public Task<DSMEnvelope<PhotoContent>> GetAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<PhotoContent>(nameof(PhotosFacade), async envelope =>
        {
            if (!ProxyIds.IsValid(id, ProxyIds.Photo)) return envelope.NotFound("Photo");
            // Members get photos shown in the directory, and the flyers of approved events on the calendar.
            if (!user.IsAdmin && !await uow.Directory.AnyAsync(d => d.PhotoProxy == id, cancellationToken)
                && !await uow.Photos.Query().AnyAsync(p => p.Proxy == id && uow.CalendarEvents.Query()
                    .Any(e => e.FlyerPhotoId == p.PhotoID && e.IsActive && e.Status == CalendarFacade.Approved), cancellationToken))
                return envelope.NotFound("Photo");

            var photo = await uow.Photos.Query().Where(p => p.Proxy == id && p.IsActive)
                .Select(p => new PhotoContent(p.Content, p.ContentType, p.Sha256)).FirstOrDefaultAsync(cancellationToken);
            return photo is null ? envelope.NotFound("Photo") : envelope.Succeed(photo);
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(PhotosFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var photo = await uow.Photos.Query(asNoTracking: false).FirstOrDefaultAsync(p => p.Proxy == id, cancellationToken);
            if (photo is null) return envelope.NotFound("Photo");

            // Nothing else points at a photo, so once its member is unlinked the row (and its bytes) can go.
            var holders = await uow.Members.Query(asNoTracking: false).Where(m => m.PhotoId == photo.PhotoID).ToListAsync(cancellationToken);
            // A member's photo is only taken off by the bishopric and the secretaries (a Leader still removes flyers).
            if (holders.Count > 0 && !user.CanManageMemberPhotos) return envelope.Forbidden();
            foreach (var m in holders) m.PhotoId = null;
            // A flyer: the events that show it lose it.
            var events = await uow.CalendarEvents.Query(asNoTracking: false).Where(e => e.FlyerPhotoId == photo.PhotoID).ToListAsync(cancellationToken);
            foreach (var e in events) e.FlyerPhotoId = null;
            // A mentorship post's picture: the post keeps its text. A post that only had the picture goes away (with a
            // note in its body, since CK_MentorshipPosts_Content wants something left).
            var posts = await uow.MentorshipPosts.Query(asNoTracking: false).Where(p => p.PhotoId == photo.PhotoID).ToListAsync(cancellationToken);
            foreach (var p in posts)
            {
                if (p.Body is null && p.LinkUrl is null && p.ScriptureRef is null)
                {
                    p.Body = "(imagen eliminada)";
                    p.IsActive = false;
                }
                p.PhotoId = null;
            }
            uow.Photos.Remove(photo);
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });

    /// <summary>The image type from the file's first bytes, or null when it is not a supported image.</summary>
    public static string? SniffImageType(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        if (b.Length >= 6 && (b[..6].SequenceEqual("GIF87a"u8) || b[..6].SequenceEqual("GIF89a"u8))) return "image/gif";
        return null;
    }
}
