using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Ysa14.Business.Services;

namespace Ysa14.WebApi.Host.Services;

/// <summary>
/// Sends WhatsApp template messages with Meta's WhatsApp Cloud API
/// (POST https://graph.facebook.com/{version}/{phone-number-id}/messages). Settings: section "WhatsApp".
/// </summary>
public sealed class WhatsAppCloudSender(IHttpClientFactory httpClientFactory, IOptionsSnapshot<WhatsAppOptions> options,
    ILogger<WhatsAppCloudSender> logger) : IWhatsAppSender
{
    public bool Enabled => options.Value.Enabled;

    public async Task<WhatsAppResult> SendTemplateAsync(string toE164, string template, string language,
        IReadOnlyList<string> bodyParameters, CancellationToken cancellationToken = default)
    {
        var wa = options.Value;
        if (!wa.Enabled) return new WhatsAppResult(false, null, "WhatsApp is not set up");
        var body = new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to = toE164.TrimStart('+'),
            type = "template",
            template = new
            {
                name = template,
                language = new { code = language },
                components = new object[]
                {
                    new { type = "body", parameters = bodyParameters.Select(p => new { type = "text", text = p }).ToArray() },
                },
            },
        };
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post,
                $"https://graph.facebook.com/{Uri.EscapeDataString(wa.ApiVersion)}/{Uri.EscapeDataString(wa.PhoneNumberId)}/messages")
            {
                Content = JsonContent.Create(body),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", wa.AccessToken);
            using var response = await httpClientFactory.CreateClient(nameof(WhatsAppCloudSender)).SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var ok = JsonSerializer.Deserialize<SendResponse>(text);
                return new WhatsAppResult(true, ok?.Messages?.FirstOrDefault()?.Id, null);
            }
            var error = TryError(text);
            logger.LogWarning("WhatsApp refused a message ({Status}): {Error}", (int)response.StatusCode, error);
            return new WhatsAppResult(false, null, error ?? $"HTTP {(int)response.StatusCode}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogError(ex, "Could not reach WhatsApp.");
            return new WhatsAppResult(false, null, "WhatsApp could not be reached");
        }
    }

    /// <summary>"(131026) Message undeliverable" from Meta's error answer, or null.</summary>
    public static string? TryError(string text)
    {
        try
        {
            var e = JsonSerializer.Deserialize<ErrorResponse>(text)?.Error;
            if (e is null) return null;
            var detail = e.Data?.Details;
            return $"({e.Code}) {e.Message}{(string.IsNullOrWhiteSpace(detail) ? "" : ": " + detail)}";
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record SendResponse([property: JsonPropertyName("messages")] List<SentMessage>? Messages);
    private sealed record SentMessage([property: JsonPropertyName("id")] string? Id);
    private sealed record ErrorResponse([property: JsonPropertyName("error")] ErrorBody? Error);
    private sealed record ErrorBody(
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("code")] int Code,
        [property: JsonPropertyName("error_data")] ErrorData? Data);
    private sealed record ErrorData([property: JsonPropertyName("details")] string? Details);
}
