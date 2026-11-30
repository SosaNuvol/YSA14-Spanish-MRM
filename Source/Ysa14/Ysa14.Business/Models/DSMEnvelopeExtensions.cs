using NVL9.DSM.Core;

namespace Ysa14.Business.Models;

/// <summary>
/// Extension methods for converting DSMEnvelope to DSMEnvelopeDto.
/// Provides a clean API contract by mapping internal telemetry data to public DTOs.
/// </summary>
public static class DSMEnvelopeExtensions
{
    /// <summary>
    /// Converts a DSMEnvelope to a DSMEnvelopeDto for API responses.
    /// Maps internal DSM telemetry data to a clean public contract.
    /// </summary>
    /// <typeparam name="T">The type of the payload</typeparam>
    /// <param name="envelope">The DSM envelope from the facade layer</param>
    /// <returns>A clean DSMEnvelopeDto for API consumers</returns>
    public static DSMEnvelopeDto<T> ToDto<T>(this DSMEnvelope<T> envelope)
    {
        var dto = new DSMEnvelopeDto<T>
        {
            UniqueIEID = envelope.UniqueIEID,
            ErrorIEID = envelope.ErrorIEID,
            ApiTraceId = envelope.ApiTraceId,
            Message = envelope.DTOMessage,
            Code = envelope.Code.Code,
            ValidationErrors = envelope.ValidationErrors,
            Data = envelope.Value
        };

        return dto;
    }

    /// <summary>
    /// Creates a DSMEnvelopeDto from a DSMEnvelope with a custom message override.
    /// </summary>
    /// <typeparam name="T">The type of the payload</typeparam>
    /// <param name="envelope">The DSM envelope from the facade layer</param>
    /// <param name="customMessage">Custom message to override the default</param>
    /// <returns>A clean DSMEnvelopeDto for API consumers</returns>
    public static DSMEnvelopeDto<T> ToDto<T>(this DSMEnvelope<T> envelope, string customMessage)
    {
        var dto = envelope.ToDto();
        dto.Message = customMessage;
        return dto;
    }
}
