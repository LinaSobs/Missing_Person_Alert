namespace Tholana.Api.Services;

/// <summary>
/// SMTP settings, read from the "Email" configuration section.
/// On a host, set them as environment variables: Email__Host, Email__Port, Email__Username,
/// Email__Password, Email__FromAddress, Email__FromName and Email__EnableSsl.
/// </summary>
public sealed class EmailOptions
{
    /// <summary>"Smtp" (default), "Brevo", or "Mailjet". Use an HTTPS API provider on hosts that block SMTP ports.</summary>
    public string Provider { get; set; } = "Smtp";

    /// <summary>Public API key for Brevo or Mailjet (Email__ApiKey), depending on the selected provider.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Private API key for Mailjet (Email__ApiSecret). Only used when Provider is "Mailjet".</summary>
    public string ApiSecret { get; set; } = string.Empty;

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "Tholana";
    public bool EnableSsl { get; set; } = true;
}
