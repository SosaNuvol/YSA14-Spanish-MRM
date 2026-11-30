using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Mvc;
using NVL9.DSM.Core;
using NVL9.DSM.Core.Codes;
using Ysa14.Business.Dsm;
using Ysa14.Business.Models;
using Ysa14.WebApi.Host.Extensions;

namespace Ysa14.WebApi.Host.Controllers.Base;

/// <summary>
/// Base for the API controllers. Each action starts its own envelope (the root of the request's DSM call graph),
/// calls one facade, ends its envelope from the facade's outcome, and maps that outcome to a status code.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class BaseApiController(ILogger logger) : ControllerBase
{
    protected ILogger Logger { get; } = logger;

    protected async Task<IActionResult> RespondAsync<T>(string className, Func<Task<DSMEnvelope<T>>> operation,
        [CallerMemberName] string operationName = "")
    {
        var envelope = HttpContext.BeginDsm<T>(className, operationName);
        try
        {
            var result = await operation();
            if (result.IsSuccessful())
            {
                envelope.Succeed(result.Value!);
                return Ok(envelope.ToDto());
            }
            envelope.FailWith(result);
            if (result.HasValidationErrors())
            {
                var invalid = envelope.ToDto();
                invalid.ValidationErrors = result.ValidationErrors;
                return BadRequest(invalid);
            }
            if (result.Code.Code == (int)DSMEnvelopeCodeEnum.API_APPVLD_02010) return NotFound(envelope.ToDto());
            if (result.Code.Code == (int)DSMEnvelopeCodeEnum.API_DATABASE_03022)
                return StatusCode(StatusCodes.Status403Forbidden, envelope.ToDto());
            return StatusCode(StatusCodes.Status500InternalServerError, envelope.ToDto("The request failed."));
        }
        catch (Exception ex)
        {
            envelope.Error(ex);
            Logger.LogError(ex, "{Controller}.{Operation} failed", className, operationName);
            return StatusCode(StatusCodes.Status500InternalServerError, envelope.ToDto("The request failed."));
        }
    }
}
