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

/// <summary>The ward roster (YSA.Members).</summary>
public interface IMembersFacade
{
    /// <summary>
    /// Admins: every active member, all fields. Members: only the people who hold a calling now, with name, phone,
    /// email and photo.
    /// </summary>
    Task<DSMEnvelope<List<MemberDoc>>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Create or update a member (admins only). A new member's id is a YSME proxy made by the page.</summary>
    Task<DSMEnvelope<SavedDto>> SaveAsync(string id, MemberDoc doc, CancellationToken cancellationToken = default);

    /// <summary>Deactivate a member (admins only).</summary>
    Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class MembersFacade(IUnitOfWork uow, ICurrentUser user) : IMembersFacade
{
    public Task<DSMEnvelope<List<MemberDoc>>> ListAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<List<MemberDoc>>(nameof(MembersFacade), async envelope =>
        {
            if (!user.IsAdmin)
            {
                var holders = await uow.Directory
                    .Where(d => d.MemberProxy != null)
                    .Select(d => new { d.MemberProxy, d.GivenNames, d.Surnames, d.PreferredName, d.Phone, d.Email, d.PhotoProxy })
                    .Distinct()
                    .ToListAsync(cancellationToken);
                return envelope.Succeed(holders.Select(h => new MemberDoc
                {
                    Id = h.MemberProxy!,
                    Given = h.GivenNames,
                    Surname = h.Surnames,
                    Pref = h.PreferredName,
                    Phone = h.Phone,
                    Email = h.Email,
                    Photo = h.PhotoProxy,
                }).ToList());
            }

            var rows = await uow.Members.Query()
                .Where(m => m.IsActive)
                .Select(m => new MemberDoc
                {
                    Id = m.Proxy,
                    Given = m.GivenNames,
                    Surname = m.Surnames,
                    Pref = m.PreferredName,
                    Gender = m.Gender,
                    Age = m.Age,
                    Phone = m.Phone,
                    Email = m.Email,
                    Notes = m.Notes,
                    Photo = m.Photo != null && m.Photo.IsActive ? m.Photo.Proxy : null,
                    Updated = m.ModifiedDate.ToUnixTimeMilliseconds(),
                })
                .ToListAsync(cancellationToken);
            return envelope.Succeed(rows);
        });

    public Task<DSMEnvelope<SavedDto>> SaveAsync(string id, MemberDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<SavedDto>(nameof(MembersFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            if (!ProxyIds.IsValid(id, ProxyIds.Member)) return envelope.Invalid("id", "Not a member id.");

            var errors = new ValidationErrorCollector();
            var given = errors.Text(doc.Given, "given", 100, required: true);
            var surname = errors.Text(doc.Surname, "surname", 100, required: true);
            var pref = errors.Text(doc.Pref, "pref", 100);
            var gender = errors.Text(doc.Gender, "gender", 20);
            var phone = errors.Text(doc.Phone, "phone", 30);
            var email = errors.Text(doc.Email, "email", 254);
            var notes = errors.Text(doc.Notes, "notes", 2000);
            if (email is not null && !email.Contains('@')) errors.AddError("email", "email is not an email address.");
            if (doc.Age is < 0 or > 120) errors.AddError("age", "age must be between 0 and 120.");

            int? photoId = null;
            if (!string.IsNullOrEmpty(doc.Photo))
            {
                photoId = await uow.Photos.Query().Where(p => p.Proxy == doc.Photo && p.IsActive)
                    .Select(p => (int?)p.PhotoID).FirstOrDefaultAsync(cancellationToken);
                if (photoId is null) errors.AddError("photo", "That photo does not exist.");
            }
            if (errors.HasErrors()) return envelope.Invalid(errors);

            var member = await uow.Members.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id, cancellationToken);
            if (member is null)
            {
                member = new Member { Proxy = id, PartKey = ProxyIds.PartKeyOf(id) };
                await uow.Members.AddAsync(member, cancellationToken);
            }
            else if (!member.IsActive)
            {
                return envelope.NotFound("Member");
            }

            member.GivenNames = given!;
            member.Surnames = surname!;
            member.PreferredName = pref;
            member.Gender = gender;
            member.Age = doc.Age is null ? null : (byte)doc.Age.Value;
            member.Phone = phone;
            member.PhoneE164 = Phones.ToE164(phone);
            member.Email = email;
            member.Notes = notes;
            member.PhotoId = photoId;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(member.Proxy, member.ModifiedDate.ToUnixTimeMilliseconds()));
        });

    public Task<DSMEnvelope<bool>> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<bool>(nameof(MembersFacade), async envelope =>
        {
            if (!user.IsAdmin) return envelope.Forbidden();
            var member = await uow.Members.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id && m.IsActive, cancellationToken);
            if (member is null) return envelope.NotFound("Member");
            member.IsActive = false;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(true);
        });
}
