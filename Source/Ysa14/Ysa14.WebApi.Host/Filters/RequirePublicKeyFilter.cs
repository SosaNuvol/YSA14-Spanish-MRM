using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Ysa14.Business.Facades;

namespace Ysa14.WebApi.Host.Filters;

/// <summary>
/// The public request page's endpoints answer only the Worker: it sends <c>X-Ysa14-Public-Key</c> (Booking:PublicKey,
/// Worker secret PUBLIC_KEY). Without the key, or while it is not set here, they answer 404 as if they did not exist.
/// </summary>
public sealed class RequirePublicKeyFilter(IOptionsSnapshot<BookingOptions> options) : IActionFilter
{
    public const string Header = "X-Ysa14-Public-Key";
    /// <summary>The visitor's address, set by the Worker from CF-Connecting-IP (for the rate limits).</summary>
    public const string ClientIpHeader = "X-Ysa14-Client-IP";

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var key = options.Value.PublicKey;
        var sent = context.HttpContext.Request.Headers[Header].ToString();
        if (string.IsNullOrWhiteSpace(key) || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(sent), Encoding.UTF8.GetBytes(key)))
            context.Result = new NotFoundResult();
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }

    /// <summary>Who is asking, for the rate limits: the Worker's header, or the connection.</summary>
    public static string ClientIp(HttpContext http)
    {
        var h = http.Request.Headers[ClientIpHeader].ToString();
        return string.IsNullOrWhiteSpace(h) ? http.Connection.RemoteIpAddress?.ToString() ?? "unknown" : h.Trim();
    }
}
