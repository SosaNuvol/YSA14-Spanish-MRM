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

    /// <summary>
    /// Create or update a member (admins only). A new member's id is a YSME proxy made by the page. Only the bishopric
    /// and the secretaries (<see cref="ICurrentUser.CanManageMemberPhotos"/>) may change the member's photo.
    /// </summary>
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
                .Select(m => new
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
                    BirthDate = m.BirthDate,
                    Street1 = m.AddressStreet1,
                    Street2 = m.AddressStreet2,
                    City = m.AddressCity,
                    State = m.AddressState,
                    PostalCode = m.AddressPostalCode,
                    Country = m.AddressCountry,
                    Updated = m.ModifiedDate.ToUnixTimeMilliseconds(),
                })
                .ToListAsync(cancellationToken);

            // Birth date and address are only ever sent to admins (this branch).
            return envelope.Succeed(rows.Select(m => new MemberDoc
            {
                Id = m.Id,
                Given = m.Given,
                Surname = m.Surname,
                Pref = m.Pref,
                Gender = m.Gender,
                Age = m.BirthDate is { } b ? AgeOn(b, DateTime.Today) : m.Age,
                Phone = m.Phone,
                Email = m.Email,
                Notes = m.Notes,
                Photo = m.Photo,
                BirthDate = FacadeKit.Day(m.BirthDate),
                Address = m.Street1 is null && m.Street2 is null && m.City is null && m.State is null && m.PostalCode is null && m.Country is null
                    ? null
                    : new AddressDoc { Street1 = m.Street1, Street2 = m.Street2, City = m.City, State = m.State, PostalCode = m.PostalCode, Country = m.Country },
                Updated = m.Updated,
            }).ToList());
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
            var birthDate = errors.Date(doc.BirthDate, "birthDate");
            if (birthDate is { } bd && (bd.Year < 1900 || bd > DateTime.Today)) errors.AddError("birthDate", "birthDate is not a plausible date of birth.");
            var street1 = errors.Text(doc.Address?.Street1, "address.street1", 150);
            var street2 = errors.Text(doc.Address?.Street2, "address.street2", 150);
            var city = errors.Text(doc.Address?.City, "address.city", 100);
            var state = errors.Text(doc.Address?.State, "address.state", 100);
            var postal = errors.Text(doc.Address?.PostalCode, "address.postalCode", 20);
            var country = errors.Text(doc.Address?.Country, "address.country", 100);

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

            // Only the bishopric and the secretaries put, change or take off a member's photo. A Leader may still save the
            // member's other details, sending the photo the member already has.
            if (member.PhotoId != photoId && !user.CanManageMemberPhotos)
                return envelope.Forbidden();

            member.GivenNames = given!;
            member.Surnames = surname!;
            member.PreferredName = pref;
            member.Gender = gender;
            member.BirthDate = birthDate;
            member.Age = birthDate is { } born ? (byte)AgeOn(born, DateTime.Today) : doc.Age is null ? null : (byte)doc.Age.Value;
            member.AddressStreet1 = street1;
            member.AddressStreet2 = street2;
            member.AddressCity = city;
            member.AddressState = state;
            member.AddressPostalCode = postal;
            member.AddressCountry = country;
            member.Phone = phone;
            member.PhoneE164 = Phones.ToE164(phone);
            member.Email = email;
            member.Notes = notes;
            member.PhotoId = photoId;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(member.Proxy, member.ModifiedDate.ToUnixTimeMilliseconds()));
        });

    /// <summary>Whole years from <paramref name="born"/> to <paramref name="today"/>.</summary>
    public static int AgeOn(DateTime born, DateTime today)
    {
        var age = today.Year - born.Year;
        if (today.Month < born.Month || (today.Month == born.Month && today.Day < born.Day)) age--;
        return Math.Clamp(age, 0, 120);
    }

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
