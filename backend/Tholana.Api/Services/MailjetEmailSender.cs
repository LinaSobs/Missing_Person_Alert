using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Tholana.Api.Services;

/// <summary>
/// Sends transactional email through Mailjet's HTTPS Send API v3.1.
/// The sender address must be active in the Mailjet account.
/// </summary>
public sealed class MailjetEmailSender(
    IHttpClientFactory httpClientFactory,
    IOptions<EmailOptions> options,
    IHostEnvironment environment,
    ILogger<MailjetEmailSender> logger) : IAppEmailSender
{
    private bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.Value.ApiKey) &&
        !string.IsNullOrWhiteSpace(options.Value.ApiSecret) &&
        !string.IsNullOrWhiteSpace(options.Value.FromAddress);

    public bool CanSend => IsConfigured || environment.IsDevelopment();

    public async Task SendAsync(
        string toAddress,
        string subject,
        string textBody,
        string htmlBody,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!IsConfigured)
        {
            if (environment.IsDevelopment())
            {
                logger.LogWarning(
                    "EMAIL NOT CONFIGURED (development only). To: {To} | Subject: {Subject}{NewLine}{Body}",
                    toAddress,
                    subject,
                    Environment.NewLine,
                    textBody);
                return;
            }

            throw new InvalidOperationException("The Mailjet email service is not configured.");
        }

        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{settings.ApiKey}:{settings.ApiSecret}"));

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.mailjet.com/v3.1/send");

        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = JsonContent.Create(new MailjetSendRequest(
        [
            new MailjetMessage(
                new MailjetAddress(settings.FromAddress, settings.FromName),
                [new MailjetAddress(toAddress)],
                subject,
                textBody,
                htmlBody)
        ]));

        var client = httpClientFactory.CreateClient();
        using var response = await client.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Mailjet rejected a transactional email. HTTP status {Status}. Response: {ResponseBody}",
                (int)response.StatusCode,
                responseBody);
            throw new InvalidOperationException(
                $"Mailjet returned HTTP status {(int)response.StatusCode}.");
        }

        MailjetSendResponse? result;
        try
        {
            result = JsonSerializer.Deserialize<MailjetSendResponse>(responseBody);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Mailjet returned an unreadable response for a transactional email.");
            throw new InvalidOperationException("Mailjet returned an unreadable response.");
        }

        var messages = result?.Messages;
        if (messages is null ||
            messages.Count == 0 ||
            messages.Any(message => !string.Equals(message.Status, "success", StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogError(
                "Mailjet did not accept a transactional email. Response: {ResponseBody}",
                responseBody);
            throw new InvalidOperationException("Mailjet did not accept the transactional email.");
        }
    }

    private sealed record MailjetSendRequest(
        [property: JsonPropertyName("Messages")] MailjetMessage[] Messages);

    private sealed record MailjetMessage(
        [property: JsonPropertyName("From")] MailjetAddress From,
        [property: JsonPropertyName("To")] MailjetAddress[] To,
        [property: JsonPropertyName("Subject")] string Subject,
        [property: JsonPropertyName("TextPart")] string TextPart,
        [property: JsonPropertyName("HTMLPart")] string HtmlPart);

    private sealed record MailjetAddress(
        [property: JsonPropertyName("Email")] string Email,
        [property: JsonPropertyName("Name")] string? Name = null);

    private sealed class MailjetSendResponse
    {
        [JsonPropertyName("Messages")]
        public List<MailjetMessageResult>? Messages { get; set; }
    }

    private sealed class MailjetMessageResult
    {
        [JsonPropertyName("Status")]
        public string? Status { get; set; }
    }
}
