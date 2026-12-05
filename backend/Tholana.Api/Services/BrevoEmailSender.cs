using System.Net.Http.Headers;
using Microsoft.Extensions.Options;

namespace Tholana.Api.Services;

/// <summary>
/// Sends email through the Brevo web API (HTTPS, port 443). Hosts such as Render's free tier block the usual
/// SMTP ports, so this is used instead of <see cref="SmtpEmailSender"/> there.
/// The sender address (Email__FromAddress) must be verified in your Brevo account.
/// </summary>
public sealed class BrevoEmailSender(
    IHttpClientFactory httpClientFactory,
    IOptions<EmailOptions> options,
    IHostEnvironment environment,
    ILogger<BrevoEmailSender> logger) : IAppEmailSender
{
    private bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.Value.ApiKey) &&
        !string.IsNullOrWhiteSpace(options.Value.FromAddress);

    public bool CanSend => IsConfigured || environment.IsDevelopment();

    public async Task SendAsync(string toAddress, string subject, string textBody, string htmlBody, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!IsConfigured)
        {
            if (environment.IsDevelopment())
            {
                logger.LogWarning("EMAIL NOT CONFIGURED (development only). To: {To} | Subject: {Subject}{NewLine}{Body}",
                    toAddress, subject, Environment.NewLine, textBody);
                return;
            }

            throw new InvalidOperationException("The email service is not configured.");
        }

        var client = httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", settings.ApiKey);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = JsonContent.Create(new
        {
            sender = new { name = settings.FromName, email = settings.FromAddress },
            to = new[] { new { email = toAddress } },
            subject,
            htmlContent = htmlBody,
            textContent = textBody
        });

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogError("The email provider rejected a message. Status {Status}. Response: {Body}", (int)response.StatusCode, body);
            throw new InvalidOperationException($"The email provider returned status {(int)response.StatusCode}.");
        }
    }
}
