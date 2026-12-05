using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Tholana.Api.Models;

namespace Tholana.Api.Services;

public enum VerifyOutcome { Success, Invalid, Expired, TooManyAttempts }

public sealed record VerifyResult(VerifyOutcome Outcome, int AttemptsRemaining);

/// <summary>
/// Creates, emails and checks the 6-digit code that proves a person owns the email address they registered with.
/// The code is valid for 10 minutes, allows 5 wrong guesses, and can be re-sent once every 60 seconds.
/// </summary>
public sealed class EmailVerificationService(
    UserManager<AppUser> userManager,
    IAppEmailSender emailSender,
    IConfiguration configuration,
    ILogger<EmailVerificationService> logger)
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);
    public const int MaxAttempts = 5;

    /// <returns>True when a new code was sent; false when the resend cooldown is still running.</returns>
    public async Task<bool> SendCodeAsync(AppUser user, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        if (user.VerificationSentAt is { } sentAt && now - sentAt < ResendCooldown)
            return false;

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
        user.VerificationCodeHash = Hash(user, code);
        user.VerificationCodeExpiresAt = now.Add(CodeLifetime);
        user.VerificationAttempts = 0;
        user.VerificationSentAt = now;

        var update = await userManager.UpdateAsync(user);
        if (!update.Succeeded)
            throw new InvalidOperationException("Could not store the verification code: " + string.Join(" ", update.Errors.Select(e => e.Description)));

        var minutes = (int)CodeLifetime.TotalMinutes;
        var spacedCode = $"{code[..3]} {code[3..]}";
        var name = string.IsNullOrWhiteSpace(user.DisplayName) ? "there" : user.DisplayName;
        var text =
            $"Hello {name},\n\n" +
            $"Your Tholana verification code is: {spacedCode}\n\n" +
            $"It expires in {minutes} minutes. If you did not create a Tholana account, you can ignore this email.\n\n" +
            "Tholana will never ask you for this code by phone, SMS or WhatsApp.\n\n" +
            "Tholana is a student-project prototype and is not an emergency service. If someone is missing, contact SAPS immediately.";
        var html =
            $"<div style=\"font-family:Segoe UI,Arial,sans-serif;max-width:480px;margin:auto;padding:24px;color:#1f2937\">" +
            $"<h2 style=\"margin:0 0 8px;color:#0f4c81\">Tholana</h2>" +
            $"<p>Hello {WebUtility.HtmlEncode(name)},</p>" +
            $"<p>Use this code to verify your email address:</p>" +
            $"<p style=\"font-size:34px;font-weight:700;letter-spacing:8px;background:#f1f5f9;padding:16px;text-align:center;border-radius:8px\">{spacedCode}</p>" +
            $"<p>It expires in {minutes} minutes. If you did not create a Tholana account, you can ignore this email.</p>" +
            $"<p style=\"font-size:13px;color:#64748b\">Tholana will never ask you for this code by phone, SMS or WhatsApp. " +
            $"Tholana is a student-project prototype and is not an emergency service. If someone is missing, contact SAPS immediately.</p></div>";

        await emailSender.SendAsync(user.Email!, "Your Tholana verification code", text, html, cancellationToken);
        logger.LogInformation("Verification code sent for user {UserId}.", user.Id);
        return true;
    }

    public async Task<VerifyResult> VerifyAsync(AppUser user, string submittedCode)
    {
        var now = DateTimeOffset.UtcNow;

        if (user.EmailConfirmed || user.VerificationCodeHash is null || user.VerificationCodeExpiresAt is null)
            return new VerifyResult(VerifyOutcome.Invalid, 0);

        if (now > user.VerificationCodeExpiresAt)
        {
            await ClearCodeAsync(user);
            return new VerifyResult(VerifyOutcome.Expired, 0);
        }

        if (user.VerificationAttempts >= MaxAttempts)
        {
            await ClearCodeAsync(user);
            return new VerifyResult(VerifyOutcome.TooManyAttempts, 0);
        }

        var digits = new string(submittedCode.Where(char.IsDigit).ToArray());
        var expected = Encoding.UTF8.GetBytes(user.VerificationCodeHash);
        var actual = Encoding.UTF8.GetBytes(Hash(user, digits));

        if (digits.Length == 6 && CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            user.EmailConfirmed = true;
            user.VerificationCodeHash = null;
            user.VerificationCodeExpiresAt = null;
            user.VerificationAttempts = 0;
            await userManager.UpdateAsync(user);
            return new VerifyResult(VerifyOutcome.Success, MaxAttempts);
        }

        user.VerificationAttempts++;
        var remaining = MaxAttempts - user.VerificationAttempts;
        if (remaining <= 0)
        {
            await ClearCodeAsync(user);
            return new VerifyResult(VerifyOutcome.TooManyAttempts, 0);
        }

        await userManager.UpdateAsync(user);
        return new VerifyResult(VerifyOutcome.Invalid, remaining);
    }

    private async Task ClearCodeAsync(AppUser user)
    {
        user.VerificationCodeHash = null;
        user.VerificationCodeExpiresAt = null;
        user.VerificationAttempts = 0;
        await userManager.UpdateAsync(user);
    }

    // Keyed hash (HMAC-SHA256) so a leaked database row cannot be reversed into a working code.
    private string Hash(AppUser user, string code)
    {
        var key = Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"] ?? throw new InvalidOperationException("JWT signing key is not configured."));
        var data = Encoding.UTF8.GetBytes($"{user.Id}:{code}");
        return Convert.ToBase64String(HMACSHA256.HashData(key, data));
    }
}
