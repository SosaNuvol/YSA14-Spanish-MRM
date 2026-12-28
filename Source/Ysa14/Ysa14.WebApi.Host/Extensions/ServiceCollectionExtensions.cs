using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Ysa14.Business.Facades;
using Ysa14.Business.Security;
using Ysa14.Business.Services;
using Ysa14.Data.Repository;
using Ysa14.DataAccess;
using Ysa14.WebApi.Host.Authorization;

namespace Ysa14.WebApi.Host.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>DbContext, unit of work, facades and the current user.</summary>
    public static IServiceCollection AddYsa14Services(this IServiceCollection services, IConfiguration configuration)
    {
        // Read when the first DbContext is built, so every configuration source (user secrets, IIS environment,
        // test hosts) is in place by then.
        services.AddDbContext<Ysa14DbContext>((sp, o) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException(
                    "ConnectionStrings:DefaultConnection is not set. Use dotnet user-secrets (Development) or the IIS app pool environment (Production).");
            o.UseSqlServer(connectionString);
        });
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

        // The unit of work writes CreatedById/ModifiedById as the signed-in person (YSA.AppUsers.UserKey).
        services.AddScoped<IUnitOfWork>(sp =>
        {
            var context = sp.GetRequiredService<Ysa14DbContext>();
            context.CurrentUserKey = sp.GetRequiredService<ICurrentUser>().UserKey;
            return new UnitOfWork(context);
        });

        services.AddScoped<IAppUserService, AppUserService>();
        services.AddScoped<IMeFacade, MeFacade>();
        services.AddScoped<IMembersFacade, MembersFacade>();
        services.AddScoped<ICallingsFacade, CallingsFacade>();
        services.AddScoped<IMissionariesFacade, MissionariesFacade>();
        services.AddScoped<IConvertsFacade, ConvertsFacade>();
        services.AddScoped<IAgendasFacade, AgendasFacade>();
        services.AddScoped<IPhotosFacade, PhotosFacade>();
        services.AddScoped<IAppUsersFacade, AppUsersFacade>();
        services.AddScoped<ITalksFacade, TalksFacade>();
        services.AddScoped<ITalkTopicsFacade, TalkTopicsFacade>();
        services.AddScoped<IBishopricMessagesFacade, BishopricMessagesFacade>();
        services.AddScoped<ISyncHistoryFacade, SyncHistoryFacade>();
        services.AddScoped<IProgramsFacade, ProgramsFacade>();
        services.AddScoped<ICalendarFacade, CalendarFacade>();
        services.AddScoped<IMentorshipFacade, MentorshipFacade>();
        services.AddScoped<IMissionPapersFacade, MissionPapersFacade>();
        services.AddScoped<ICatalogFacade, CatalogFacade>();
        services.AddScoped<IAppointmentsFacade, AppointmentsFacade>();
        services.AddScoped<IMemberNotesFacade, MemberNotesFacade>();
        // The public request page (/cita). Read per request, so the test host and IIS variables apply.
        services.Configure<BookingOptions>(configuration.GetSection(BookingOptions.Section));
        services.AddScoped(sp => sp.GetRequiredService<Microsoft.Extensions.Options.IOptionsSnapshot<BookingOptions>>().Value);
        services.AddScoped<IPublicBookingFacade, PublicBookingFacade>();
        // Weekly WhatsApp goal reminders (section "WhatsApp"; off until its token and number id are set) and the
        // scheduled jobs' key (section "Jobs").
        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.Section));
        services.AddScoped(sp => sp.GetRequiredService<Microsoft.Extensions.Options.IOptionsSnapshot<WhatsAppOptions>>().Value);
        services.AddHttpClient(nameof(Ysa14.WebApi.Host.Services.WhatsAppCloudSender), c => c.Timeout = TimeSpan.FromSeconds(20));
        services.AddScoped<IWhatsAppSender, Ysa14.WebApi.Host.Services.WhatsAppCloudSender>();
        services.AddScoped<MentorshipReminders>();
        services.Configure<Ysa14.WebApi.Host.Filters.JobsOptions>(configuration.GetSection(Ysa14.WebApi.Host.Filters.JobsOptions.Section));
        return services;
    }

    /// <summary>
    /// Rate limits for the public request page, per visitor (the Worker's X-Ysa14-Client-IP): 60 reads a minute and
    /// 5 requests an hour. Over the limit the API answers 429.
    /// </summary>
    public static IServiceCollection AddPublicRateLimits(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(RateLimits.Public, http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                Ysa14.WebApi.Host.Filters.RequirePublicKeyFilter.ClientIp(http),
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
            o.AddPolicy(RateLimits.PublicRequest, http => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
                Ysa14.WebApi.Host.Filters.RequirePublicKeyFilter.ClientIp(http),
                _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1) }));
        });
        return services;
    }

    /// <summary>Sign-in (NOAH identity server or Cloudflare Access) and the SignedIn/Admin policies. Every endpoint needs a signed-in user unless it says otherwise.</summary>
    public static IServiceCollection AddAccessAuthentication(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        var access = configuration.GetSection(AccessOptions.Section).Get<AccessOptions>() ?? new AccessOptions();
        if (!string.IsNullOrWhiteSpace(access.DevEmail) && !environment.IsDevelopment())
            throw new InvalidOperationException(
                "Access:DevEmail is set outside the Development environment. It skips sign-in and must never be used on a server.");

        services.Configure<AccessOptions>(configuration.GetSection(AccessOptions.Section));
        services.AddHttpClient(nameof(AccessKeyStore), c => c.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<IAccessKeyStore, AccessKeyStore>();

        // NOAH identity server sign-in (the Worker's), and invitations from the Accesos tab.
        services.Configure<NoahOptions>(configuration.GetSection(NoahOptions.Section));
        services.AddHttpClient(nameof(NoahKeyStore), c => c.Timeout = TimeSpan.FromSeconds(10));
        services.AddHttpClient(nameof(NoahInvitations), c => c.Timeout = TimeSpan.FromSeconds(20));
        services.AddSingleton<INoahKeyStore, NoahKeyStore>();
        services.AddScoped<IIdentityInvitations, NoahInvitations>();

        services.AddAuthentication(CloudflareAccessHandler.SchemeName)
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, CloudflareAccessHandler>(
                CloudflareAccessHandler.SchemeName, _ => { });

        services.AddAuthorization(options =>
        {
            // Signed in AND on the access list: role None (unlisted while Access:RequireListed is on) is refused.
            var signedIn = new AuthorizationPolicyBuilder(CloudflareAccessHandler.SchemeName).RequireAuthenticatedUser()
                .RequireClaim(Ysa14Claims.Role, Roles.Member, Roles.Leader, Roles.Admin, Roles.SuperAdmin).Build();
            options.AddPolicy(Policies.SignedIn, signedIn);
            options.AddPolicy(Policies.Authenticated, p => p.AddAuthenticationSchemes(CloudflareAccessHandler.SchemeName)
                .RequireAuthenticatedUser());
            options.AddPolicy(Policies.Admin, p => p.AddAuthenticationSchemes(CloudflareAccessHandler.SchemeName)
                .RequireAuthenticatedUser().RequireClaim(Ysa14Claims.Role, Roles.Admin, Roles.SuperAdmin, Roles.Leader));
            options.AddPolicy(Policies.CallingsAdmin, p => p.AddAuthenticationSchemes(CloudflareAccessHandler.SchemeName)
                .RequireAuthenticatedUser().RequireClaim(Ysa14Claims.Role, Roles.Admin, Roles.SuperAdmin));
            options.AddPolicy(Policies.Programs, p => p.AddAuthenticationSchemes(CloudflareAccessHandler.SchemeName)
                .RequireAuthenticatedUser().RequireClaim(Ysa14Claims.Role, Roles.ProgramEditors));
            // The secretaries and the bishopric, and a counselor who receives appointments (only their own, in the facade).
            options.AddPolicy(Policies.Appointments, p => p.AddAuthenticationSchemes(CloudflareAccessHandler.SchemeName)
                .RequireAuthenticatedUser().RequireAssertion(ctx =>
                    ctx.User.FindFirst(Ysa14Claims.Role)?.Value is { } r
                    && (Roles.AppointmentEditors.Contains(r) || (Roles.AppointmentHostRoles.Contains(r) && ctx.User.HasClaim(c => c.Type == Ysa14Claims.Host)))));
            options.AddPolicy(Policies.SuperAdmin, p => p.AddAuthenticationSchemes(CloudflareAccessHandler.SchemeName)
                .RequireAuthenticatedUser().RequireClaim(Ysa14Claims.Role, Roles.SuperAdmin));
            options.DefaultPolicy = signedIn;
            options.FallbackPolicy = signedIn;
        });
        return services;
    }
}

/// <summary>Rate limit policy names.</summary>
public static class RateLimits
{
    public const string Public = "public";
    public const string PublicRequest = "public-request";
}
