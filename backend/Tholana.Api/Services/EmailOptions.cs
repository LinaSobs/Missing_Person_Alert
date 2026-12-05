namespace Tholana.Api.Services;

/// <summary>
/// SMTP settings, read from the "Email" configuration section.
/// On a host, set them as environment variables: Email__Host, Email__Port, Email__Username,
/// Email__Password, Email__FromAddress, Email__FromName and Email__EnableSsl.
/// </summary>
public sealed class EmailOptions
{
    /// <summary>"Smtp" (default) or "Brevo". Render's free web services block SMTP ports, so use "Brevo" there.</summary>
    public string Provider { get; set; } = "Smtp";

    /// <summary>API key for the Brevo email API (Email__ApiKey). Only used when Provider is "Brevo".</summary>
    public string ApiKey { get; set; } = string.Empty;

    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "Tholana";
    public bool EnableSsl { get; set; } = true;
}
