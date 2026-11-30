using System.Text.Json.Serialization;

namespace Ysa14.Business.Models;

/// <summary>
/// The fields every <see cref="DSMEnvelopeDto{T}"/> has, whatever its payload type, so the host can fill in
/// the request's Api-Trace-Id and log error responses without knowing <c>T</c>.
/// </summary>
public interface IDsmEnvelopeDto
{
    /// <summary>The id of this response.</summary>
    string UniqueIEID { get; }

    /// <summary>The id of the envelope where the error started, empty on success.</summary>
    string ErrorIEID { get; }

    /// <summary>The request's Api-Trace-Id: the error id staff report, found on every log line of the request.</summary>
    string? ApiTraceId { get; set; }

    /// <summary>The response message.</summary>
    string Message { get; }

    /// <summary>The DSM code.</summary>
    int Code { get; }

    /// <summary>Field-level validation errors, if any.</summary>
    Dictionary<string, List<string>>? ValidationErrors { get; }
}

/// <summary>
/// Generic DTO wrapper for API responses following the DSM Envelope pattern.
/// </summary>
/// <typeparam name="T">The type of the payload data</typeparam>
public class DSMEnvelopeDto<T> : IDsmEnvelopeDto
{
    /// <summary>
    /// Gets or sets the unique identifier for this request/response.
    /// </summary>
    [JsonPropertyName("uniqueIEID")]
    public string UniqueIEID { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the error identifier if an error occurred.
    /// </summary>
    [JsonPropertyName("errorIEID")]
    public string ErrorIEID { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the API trace ID for distributed tracing.
    /// </summary>
    [JsonPropertyName("apiTraceId")]
    public string? ApiTraceId { get; set; }

    /// <summary>
    /// Gets or sets the response message.
    /// </summary>
    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the response code.
    /// </summary>
    [JsonPropertyName("code")]
    public int Code { get; set; }

    /// <summary>
    /// Gets or sets the validation errors if any.
    /// </summary>
    [JsonPropertyName("validationErrors")]
    public Dictionary<string, List<string>>? ValidationErrors { get; set; }

    /// <summary>
    /// Gets or sets the response payload data.
    /// </summary>
    [JsonPropertyName("payload")]
    public T? Data { get; set; }

    /// <summary>
    /// Creates a successful response.
    /// </summary>
    public static DSMEnvelopeDto<T> Success(T data, string message = "Success")
    {
        return new DSMEnvelopeDto<T>
        {
            UniqueIEID = Guid.NewGuid().ToString(),
            Code = 0,
            Message = message,
            Data = data
        };
    }

    /// <summary>
    /// Creates an error response.
    /// </summary>
    public static DSMEnvelopeDto<T> Error(string message, int code = -1)
    {
        return new DSMEnvelopeDto<T>
        {
            UniqueIEID = Guid.NewGuid().ToString(),
            ErrorIEID = Guid.NewGuid().ToString(),
            Code = code,
            Message = message
        };
    }

    /// <summary>
    /// Creates a validation error response.
    /// </summary>
    public static DSMEnvelopeDto<T> ValidationError(Dictionary<string, List<string>> errors)
    {
        return new DSMEnvelopeDto<T>
        {
            UniqueIEID = Guid.NewGuid().ToString(),
            ErrorIEID = Guid.NewGuid().ToString(),
            Code = 422,
            Message = "Validation failed",
            ValidationErrors = errors
        };
    }
}
