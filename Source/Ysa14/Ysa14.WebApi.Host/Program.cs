using NLog;
using NLog.Web;
using Ysa14.WebApi.Host.Extensions;
using Ysa14.WebApi.Host.Filters;
using Ysa14.WebApi.Host.Logging;
using Ysa14.WebApi.Host.Middlewares;

// Logging is set up before anything else so that startup failures are written to the log too.
// nlog.config describes the outputs: the DSM-only files and the general application log.
var logger = LogManager.Setup()
    .LoadConfigurationFromAppSettings(basePath: AppContext.BaseDirectory)
    .GetCurrentClassLogger();

// NVL9.DSM.Core prints its envelopes to the console; send them to NLog as well.
DsmConsoleCapture.Install();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Logging.ClearProviders();
    builder.Host.UseNLog(new NLogAspNetCoreOptions { RemoveLoggerFactoryFilter = false });

    // Every response carries the request's Api-Trace-Id, and every error response is logged once with it.
    // Writes need the X-Requested-With: ysa14 header (CSRF guard).
    builder.Services.AddControllers(options =>
        {
            options.Filters.Add<ErrorResponseFilter>();
            options.Filters.Add<RequireAppHeaderFilter>();
        })
        .ConfigureApiBehaviorOptions(options =>
            options.InvalidModelStateResponseFactory = ModelValidationResponse.Create);

    builder.Services.AddYsa14Services(builder.Configuration);
    builder.Services.AddAccessAuthentication(builder.Configuration, builder.Environment);
    builder.Services.AddPublicRateLimits();

    var app = builder.Build();

    // Warn (application log) about any DSM envelope a request leaves without exactly one outcome.
    app.UseMiddleware<DsmEnvelopeAuditMiddleware>();

    // Captures Api-Trace-Id and Idempotency-Key-Id, or makes a trace id when the client sends none.
    app.UseDSMTraceHeaders();

    // An exception that escapes a controller becomes a 500 envelope with the Api-Trace-Id, not an empty 500.
    app.UseMiddleware<UnhandledExceptionMiddleware>();

    app.UseMiddleware<DSMAccessorMiddleware>();

    // No CORS: the page and the API share one origin (the Worker forwards /api/* to this API).
    app.UseAuthentication();
    app.UseAuthorization();

    // Per-visitor limits on the public request page (/cita).
    app.UseRateLimiter();

    app.MapControllers();

    logger.Info("YSA14 API starting in {Environment}.", app.Environment.EnvironmentName);
    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    logger.Fatal(ex, "YSA14 API stopped because of an unhandled exception.");
    throw;
}
finally
{
    LogManager.Shutdown();
}

/// <summary>Entry point, visible to the integration tests.</summary>
public partial class Program;
