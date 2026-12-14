using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace Ysa14.WebApi.Host.Filters;

/// <summary>Settings for the scheduled jobs the Worker starts (section "Jobs").</summary>
public sealed class JobsOptions
{
    public const string Section = "Jobs";

    /// <summary>
    /// The key the Worker's schedule sends in X-Ysa14-Job-Key. Empty: the job endpoints answer 404. Set as the IIS app
    /// pool variable Jobs__Key and as the Worker secret JOB_KEY; never in appsettings.
    /// </summary>
    public string Key { get; set; } = "";
}

/// <summary>
/// The scheduled jobs' endpoints answer only the Worker's schedule (X-Ysa14-Job-Key). Without the key, or while it is
/// not set here, they answer 404 as if they did not exist.
/// </summary>
public sealed class RequireJobKeyFilter(IOptionsSnapshot<JobsOptions> options) : IActionFilter
{
    public const string Header = "X-Ysa14-Job-Key";

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var key = options.Value.Key;
        var sent = context.HttpContext.Request.Headers[Header].ToString();
        if (string.IsNullOrWhiteSpace(key) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(key)))
            context.Result = new NotFoundResult();
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
