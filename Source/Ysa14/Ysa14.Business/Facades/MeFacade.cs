using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using Ysa14.Business.Dsm;
using Ysa14.Business.Security;
using Ysa14.Business.Services;
using Ysa14.Data.Models.YSA;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>Who is signed in.</summary>
public interface IMeFacade
{
    /// <summary>
    /// The signed-in email and role. Records the sign-in time, and adds an inactive YSA.AppUsers row (an access request)
    /// for an email that has none.
    /// </summary>
    Task<DSMEnvelope<MeDto>> GetAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class MeFacade(IUnitOfWork uow, ICurrentUser user, IWhatsAppSender whatsApp) : IMeFacade
{
    public Task<DSMEnvelope<MeDto>> GetAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MeDto>(nameof(MeFacade), async envelope =>
        {
            // Every email that signs in gets a YSA.AppUsers row. Someone not on the list yet gets an inactive one, so the
            // bishopric sees them under "Asked for access" in the Access screen and can let them in with one click.
            var mentorship = user.IsSuperAdmin;
            if (!string.IsNullOrEmpty(user.Email))
            {
                var row = await uow.AppUsers.Query(asNoTracking: false).FirstOrDefaultAsync(u => u.Email == user.Email, cancellationToken);
                var now = DateTimeOffset.UtcNow;
                if (row is null)
                {
                    row = new AppUser { Email = user.Email, UserKey = Guid.NewGuid(), Role = Roles.Member, IsActive = false, LastSignInDate = now };
                    await uow.AppUsers.AddAsync(row, cancellationToken);
                    try
                    {
                        await uow.SaveChangesAsync(cancellationToken);
                    }
                    catch (DbUpdateException)
                    {
                        // A second tab made the same row a moment ago (UQ_AppUsers_Email). Nothing to do.
                    }
                }
                else if (row.LastSignInDate is null || now - row.LastSignInDate > TimeSpan.FromHours(1))
                {
                    row.LastSignInDate = now;
                    await uow.SaveChangesAsync(cancellationToken);
                }
            }
            // The mission leader sees the Mentoría tab (read only) while they are on the list.
            if (!mentorship && user.Role != Roles.None && !string.IsNullOrEmpty(user.Email))
                mentorship = await uow.AppUsers.Query().AnyAsync(u => u.Email == user.Email && u.IsActive && u.CanSeeMentorship, cancellationToken);
            return envelope.Succeed(new MeDto(user.Email, user.Role, user.CanReadNotes, user.AppointmentHost, user.SeesOnlyOwnAppointments, mentorship,
                // Citas sends reminders straight from the ward's number when WhatsApp is set up on the API.
                WhatsApp: whatsApp.Enabled && user.CanSeeAppointments, MemberPhotos: user.CanManageMemberPhotos, PrivateContact: user.CanSeePrivateContact));
        });
}
