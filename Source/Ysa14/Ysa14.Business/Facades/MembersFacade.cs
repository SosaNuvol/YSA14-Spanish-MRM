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

    /// <summary>
    /// The signed-in person's own privacy: the member record(s) with their sign-in email. Anyone on the list (Members
    /// included) may read and change their own; nobody else's.
    /// </summary>
    Task<DSMEnvelope<MyPrivacyDoc>> GetMyPrivacyAsync(CancellationToken cancellationToken = default);

    /// <summary>Keep the signed-in person's own phone, email or address private (or not).</summary>
    Task<DSMEnvelope<MyPrivacyDoc>> SaveMyPrivacyAsync(MyPrivacyDoc doc, CancellationToken cancellationToken = default);

    /// <summary>
    /// The bishopric and the secretaries: the member's current address is right as it is (how: staff, or cita-same
    /// when the member said so on /cita). Records when, who and how.
    /// </summary>
    Task<DSMEnvelope<MemberDoc>> ConfirmAddressAsync(string id, AddressConfirmDoc doc, CancellationToken cancellationToken = default);

    /// <summary>
    /// The bishopric and the secretaries: the member's current address is now in LCR too ("Ya actualizado en LCR").
    /// LCR's address becomes the current one, so the member leaves the Direcciones vs LCR list.
    /// </summary>
    Task<DSMEnvelope<MemberDoc>> MarkLcrUpdatedAsync(string id, CancellationToken cancellationToken = default);
}

/// <summary>
/// A member's own privacy. <see cref="Found"/> is false when no member record has the person's sign-in email (then the
/// secretaries set it for them).
/// </summary>
public sealed class MyPrivacyDoc
{
    public bool Found { get; set; }
    public string? Name { get; set; }
    public bool PhonePrivate { get; set; }
    public bool EmailPrivate { get; set; }
    public bool AddressPrivate { get; set; }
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
                    PhonePrivate = m.PhonePrivate,
                    EmailPrivate = m.EmailPrivate,
                    AddressPrivate = m.AddressPrivate,
                    LcrStreet1 = m.LcrAddressStreet1,
                    LcrStreet2 = m.LcrAddressStreet2,
                    LcrCity = m.LcrAddressCity,
                    LcrState = m.LcrAddressState,
                    LcrPostalCode = m.LcrAddressPostalCode,
                    LcrCountry = m.LcrAddressCountry,
                    m.LcrAddressDate,
                    m.LcrUpdatedDate,
                    m.LcrUpdatedBy,
                    m.AddressConfirmedDate,
                    m.AddressConfirmedBy,
                    m.AddressConfirmedHow,
                    Updated = m.ModifiedDate.ToUnixTimeMilliseconds(),
                })
                .ToListAsync(cancellationToken);

            // What a member keeps private goes only to the bishopric and the secretaries; Leaders get the flag instead.
            var all = user.CanSeePrivateContact;

            // Birth date and address are only ever sent to admins (this branch).
            return envelope.Succeed(rows.Select(m =>
            {
                var address = Address(m.Street1, m.Street2, m.City, m.State, m.PostalCode, m.Country);
                var doc = new MemberDoc
                {
                    Id = m.Id,
                    Given = m.Given,
                    Surname = m.Surname,
                    Pref = m.Pref,
                    Gender = m.Gender,
                    Age = m.BirthDate is { } b ? AgeOn(b, DateTime.Today) : m.Age,
                    Phone = m.PhonePrivate && !all ? null : m.Phone,
                    Email = m.EmailPrivate && !all ? null : m.Email,
                    Notes = m.Notes,
                    Photo = m.Photo,
                    BirthDate = FacadeKit.Day(m.BirthDate),
                    PhonePrivate = m.PhonePrivate ? true : null,
                    EmailPrivate = m.EmailPrivate ? true : null,
                    AddressPrivate = m.AddressPrivate ? true : null,
                    Address = m.AddressPrivate && !all ? null : address,
                    Updated = m.Updated,
                };
                // The address check against LCR: only the bishopric and the secretaries.
                if (all)
                {
                    var lcr = Address(m.LcrStreet1, m.LcrStreet2, m.LcrCity, m.LcrState, m.LcrPostalCode, m.LcrCountry);
                    doc.LcrAddress = lcr;
                    doc.LcrAddressDate = m.LcrAddressDate?.ToUnixTimeMilliseconds();
                    doc.LcrUpdated = m.LcrUpdatedDate?.ToUnixTimeMilliseconds();
                    doc.LcrUpdatedBy = m.LcrUpdatedBy;
                    doc.AddressDiffers = m.LcrAddressDate is not null && address is not null && !Addresses.Same(address, lcr) ? true : null;
                    doc.AddressConfirmed = m.AddressConfirmedDate?.ToUnixTimeMilliseconds();
                    doc.AddressConfirmedBy = m.AddressConfirmedBy;
                    doc.AddressConfirmedHow = m.AddressConfirmedHow;
                }
                return doc;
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

            // Someone who does not see what the member keeps private (a Leader) got it left out, so the stored value stays;
            // only the bishopric and the secretaries change the privacy itself.
            var all = user.CanSeePrivateContact;
            member.GivenNames = given!;
            member.Surnames = surname!;
            member.PreferredName = pref;
            member.Gender = gender;
            member.BirthDate = birthDate;
            member.Age = birthDate is { } born ? (byte)AgeOn(born, DateTime.Today) : doc.Age is null ? null : (byte)doc.Age.Value;
            if (all || !member.AddressPrivate)
            {
                // A changed address counts as confirmed now, by whoever saved it (and "cita" when it came from /cita).
                var before = Address(member.AddressStreet1, member.AddressStreet2, member.AddressCity, member.AddressState, member.AddressPostalCode, member.AddressCountry);
                var after = Address(street1, street2, city, state, postal, country);
                if (!SameText(before, after) && after is not null)
                {
                    member.AddressConfirmedDate = DateTimeOffset.Now;
                    member.AddressConfirmedBy = Who();
                    member.AddressConfirmedHow = doc.AddressConfirmedHow == "cita" ? "cita" : "staff";
                }
                else if (after is null)
                {
                    member.AddressConfirmedDate = null;
                    member.AddressConfirmedBy = null;
                    member.AddressConfirmedHow = null;
                }
                member.AddressStreet1 = street1;
                member.AddressStreet2 = street2;
                member.AddressCity = city;
                member.AddressState = state;
                member.AddressPostalCode = postal;
                member.AddressCountry = country;
            }
            if (all)
            {
                if (doc.PhonePrivate is { } pp) member.PhonePrivate = pp;
                if (doc.EmailPrivate is { } ep) member.EmailPrivate = ep;
                if (doc.AddressPrivate is { } ap) member.AddressPrivate = ap;
            }
            if (all || !member.PhonePrivate)
            {
                member.Phone = phone;
                member.PhoneE164 = Phones.ToE164(phone);
            }
            if (all || !member.EmailPrivate) member.Email = email;
            member.Notes = notes;
            member.PhotoId = photoId;

            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(new SavedDto(member.Proxy, member.ModifiedDate.ToUnixTimeMilliseconds()));
        });

    public Task<DSMEnvelope<MyPrivacyDoc>> GetMyPrivacyAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MyPrivacyDoc>(nameof(MembersFacade), async envelope =>
        {
            var mine = await MineAsync(cancellationToken);
            return envelope.Succeed(Privacy(mine));
        });

    public Task<DSMEnvelope<MyPrivacyDoc>> SaveMyPrivacyAsync(MyPrivacyDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MyPrivacyDoc>(nameof(MembersFacade), async envelope =>
        {
            var mine = await MineAsync(cancellationToken, tracking: true);
            if (mine.Count == 0) return envelope.NotFound("Member");
            foreach (var m in mine)
            {
                m.PhonePrivate = doc.PhonePrivate;
                m.EmailPrivate = doc.EmailPrivate;
                m.AddressPrivate = doc.AddressPrivate;
            }
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(Privacy(mine));
        });

    /// <summary>The active member records whose email is the signed-in (verified) email; none for someone not on the list.</summary>
    private async Task<List<Member>> MineAsync(CancellationToken cancellationToken, bool tracking = false)
    {
        var email = MemberNotesFacade.NormalizeEmail(user.Email);
        if (email is null || user.Role == Roles.None) return [];
        return await uow.Members.Query(asNoTracking: !tracking)
            .Where(m => m.IsActive && m.Email != null && m.Email.Trim().ToLower() == email)
            .ToListAsync(cancellationToken);
    }

    private static MyPrivacyDoc Privacy(List<Member> mine) => mine.Count == 0
        ? new MyPrivacyDoc { Found = false }
        : new MyPrivacyDoc
        {
            Found = true,
            Name = $"{(string.IsNullOrWhiteSpace(mine[0].PreferredName) ? mine[0].GivenNames : mine[0].PreferredName)} {mine[0].Surnames}".Trim(),
            PhonePrivate = mine.Any(m => m.PhonePrivate),
            EmailPrivate = mine.Any(m => m.EmailPrivate),
            AddressPrivate = mine.Any(m => m.AddressPrivate),
        };

    public Task<DSMEnvelope<MemberDoc>> ConfirmAddressAsync(string id, AddressConfirmDoc doc, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MemberDoc>(nameof(MembersFacade), async envelope =>
        {
            if (!user.CanSeePrivateContact) return envelope.Forbidden();
            var how = doc.How is "staff" or "cita-same" ? doc.How : null;
            if (how is null) return envelope.Invalid("how", "how is staff or cita-same.");
            var member = await uow.Members.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id && m.IsActive, cancellationToken);
            if (member is null) return envelope.NotFound("Member");
            if (Address(member.AddressStreet1, member.AddressStreet2, member.AddressCity, member.AddressState, member.AddressPostalCode, member.AddressCountry) is null)
                return envelope.Invalid("address", "The member has no address to confirm.");
            member.AddressConfirmedDate = DateTimeOffset.Now;
            member.AddressConfirmedBy = Who();
            member.AddressConfirmedHow = how;
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(Check(member));
        });

    public Task<DSMEnvelope<MemberDoc>> MarkLcrUpdatedAsync(string id, CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MemberDoc>(nameof(MembersFacade), async envelope =>
        {
            if (!user.CanSeePrivateContact) return envelope.Forbidden();
            var member = await uow.Members.Query(asNoTracking: false).FirstOrDefaultAsync(m => m.Proxy == id && m.IsActive, cancellationToken);
            if (member is null) return envelope.NotFound("Member");
            var now = DateTimeOffset.Now;
            member.LcrAddressStreet1 = member.AddressStreet1;
            member.LcrAddressStreet2 = member.AddressStreet2;
            member.LcrAddressCity = member.AddressCity;
            member.LcrAddressState = member.AddressState;
            member.LcrAddressPostalCode = member.AddressPostalCode;
            member.LcrAddressCountry = member.AddressCountry;
            member.LcrAddressDate = now;
            member.LcrUpdatedDate = now;
            member.LcrUpdatedBy = Who();
            await uow.SaveChangesAsync(cancellationToken);
            return envelope.Succeed(Check(member));
        });

    /// <summary>The address check of one member, as the list sends it to the bishopric and the secretaries.</summary>
    private static MemberDoc Check(Member m)
    {
        var address = Address(m.AddressStreet1, m.AddressStreet2, m.AddressCity, m.AddressState, m.AddressPostalCode, m.AddressCountry);
        var lcr = Address(m.LcrAddressStreet1, m.LcrAddressStreet2, m.LcrAddressCity, m.LcrAddressState, m.LcrAddressPostalCode, m.LcrAddressCountry);
        return new MemberDoc
        {
            Id = m.Proxy,
            Address = address,
            LcrAddress = lcr,
            LcrAddressDate = m.LcrAddressDate?.ToUnixTimeMilliseconds(),
            LcrUpdated = m.LcrUpdatedDate?.ToUnixTimeMilliseconds(),
            LcrUpdatedBy = m.LcrUpdatedBy,
            AddressDiffers = m.LcrAddressDate is not null && address is not null && !Addresses.Same(address, lcr) ? true : null,
            AddressConfirmed = m.AddressConfirmedDate?.ToUnixTimeMilliseconds(),
            AddressConfirmedBy = m.AddressConfirmedBy,
            AddressConfirmedHow = m.AddressConfirmedHow,
            Updated = m.ModifiedDate.ToUnixTimeMilliseconds(),
        };
    }

    private static AddressDoc? Address(string? street1, string? street2, string? city, string? state, string? postal, string? country)
    {
        var a = new AddressDoc { Street1 = street1, Street2 = street2, City = city, State = state, PostalCode = postal, Country = country };
        return Addresses.IsEmpty(a) ? null : a;
    }

    /// <summary>Exactly the same text (a typo fixed is a change, even if <see cref="Addresses.Same"/> calls it the same).</summary>
    private static bool SameText(AddressDoc? a, AddressDoc? b) =>
        (a is null && b is null) || (a is not null && b is not null && a.Street1 == b.Street1 && a.Street2 == b.Street2 &&
            a.City == b.City && a.State == b.State && a.PostalCode == b.PostalCode && a.Country == b.Country);

    /// <summary>Who confirms or marks: the sign-in email.</summary>
    private string? Who() => string.IsNullOrWhiteSpace(user.Email) ? null : user.Email.Trim()[..Math.Min(254, user.Email.Trim().Length)];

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
