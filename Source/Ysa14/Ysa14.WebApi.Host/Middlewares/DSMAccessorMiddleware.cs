namespace Ysa14.WebApi.Host.Middlewares;

/// <summary>
/// Middleware for initializing the DSM Accessor with HTTP context.
/// This is a placeholder - integrate with NVL9.DSM.Core when the submodule is added.
/// </summary>
public class DSMAccessorMiddleware
{
    private readonly RequestDelegate _next;

    public DSMAccessorMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            // TODO: Initialize DSMAccessor when NVL9.DSM.Core is added
            // DSMAccessor.Init(context);

            await _next(context);
        }
        finally
        {
            // TODO: Clean up DSMAccessor when NVL9.DSM.Core is added
            // DSMAccessor.Init(null!);
        }
    }
}
