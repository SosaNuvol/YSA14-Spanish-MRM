using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Ysa14.WebApi.Host.Filters;

/// <summary>
/// CSRF guard: every write must carry <c>X-Requested-With: ysa14</c>. A browser never adds that header to a
/// cross-site form post, and a cross-site script cannot add it without a CORS preflight this API never allows.
/// </summary>
public sealed class RequireAppHeaderFilter : IActionFilter
{
    public const string Header = "X-Requested-With";
    public const string Value = "ysa14";

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method)) return;
        if (context.HttpContext.Request.Headers[Header] != Value)
            context.Result = new BadRequestObjectResult(new { error = "bad request" });
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
