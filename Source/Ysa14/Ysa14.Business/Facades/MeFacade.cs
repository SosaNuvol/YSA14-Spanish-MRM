using Microsoft.EntityFrameworkCore;
using NVL9.DSM.Core;
using Ysa14.Business.Dsm;
using Ysa14.Business.Security;
using Ysa14.DataAccess;

namespace Ysa14.Business.Facades;

/// <summary>Who is signed in.</summary>
public interface IMeFacade
{
    /// <summary>The signed-in email and role. Records the sign-in time for people listed in YSA.AppUsers.</summary>
    Task<DSMEnvelope<MeDto>> GetAsync(CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class MeFacade(IUnitOfWork uow, ICurrentUser user) : IMeFacade
{
    public Task<DSMEnvelope<MeDto>> GetAsync(CancellationToken cancellationToken = default) =>
        FacadeKit.Run<MeDto>(nameof(MeFacade), async envelope =>
        {
            if (user.UserKey is { } key)
            {
                var row = await uow.AppUsers.Query(asNoTracking: false).FirstOrDefaultAsync(u => u.UserKey == key, cancellationToken);
                var now = DateTimeOffset.UtcNow;
                if (row is not null && (row.LastSignInDate is null || now - row.LastSignInDate > TimeSpan.FromHours(1)))
                {
                    row.LastSignInDate = now;
                    await uow.SaveChangesAsync(cancellationToken);
                }
            }
            return envelope.Succeed(new MeDto(user.Email, user.Role));
        });
}
