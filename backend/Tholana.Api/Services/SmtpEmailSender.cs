using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Tholana.Api.Services;

public interface IAppEmailSender
{
    /// <summary>True when email can be sent (SMTP configured), or when running in Development.</summary>
    bool CanSend { get; }

    Task SendAsync(string toAddress, string subject, string textBody, string htmlBody, CancellationToken cancellationToken);
}

public sealed class SmtpEmailSender(
    IOptions<EmailOptions> options,
    IHostEnvironment environment,
    ILogger<SmtpEmailSender> logger) : IAppEmailSender
{
    private bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.Value.Host) &&
        !string.IsNullOrWhiteSpace(options.Value.FromAddress);

    public bool CanSend => IsConfigured || environment.IsDevelopment();

    public async Task SendAsync(string toAddress, string subject, string textBody, string htmlBody, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!IsConfigured)
        {
            if (environment.IsDevelopment())
            {
                // Development only: no SMTP server is set up, so show the message in the console.
                logger.LogWarning("EMAIL NOT CONFIGURED (development only). To: {To} | Subject: {Subject}{NewLine}{Body}",
                    toAddress, subject, Environment.NewLine, textBody);
                return;
            }

            throw new InvalidOperationException("The email service is not configured.");
        }

        using var message = new MailMessage
        {
            From = new MailAddress(settings.FromAddress, settings.FromName),
            Subject = subject,
            Body = textBody,
            IsBodyHtml = false
        };
        message.To.Add(toAddress);
        message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(htmlBody, null, "text/html"));

        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = settings.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000,
            Credentials = string.IsNullOrWhiteSpace(settings.Username)
                ? null
                : new NetworkCredential(settings.Username, settings.Password)
        };

        await client.SendMailAsync(message, cancellationToken);
    }
}
