using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using System.Net;
using System.Text;
using Tholana.Api.DTOs;
using Tholana.Api.Data;
using Tholana.Api.Models;
using Tholana.Api.Services;

namespace Tholana.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    TokenService tokenService,
    TholanaDbContext database,
    EmailVerificationService verification,
    IAppEmailSender emailSender,
    IConfiguration configuration,
    ILogger<AuthController> logger) : ControllerBase
{
    private const string GenericCodeError = "That code is incorrect or has expired. Request a new code and try again.";
    private const string GenericPasswordResetMessage = "If an account with that email address exists, a password reset link is on its way. Please check your inbox.";
    private const string InvalidPasswordResetMessage = "This password reset link is invalid or has expired. Request a new link and try again.";

    [HttpPost("register")]
    [EnableRateLimiting("emailcode")]
    public async Task<ActionResult<object>> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        // Do not create accounts that can never be verified.
        if (!emailSender.CanSend)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Email verification is temporarily unavailable. Please try again later." });

        var email = request.Email.Trim().ToLowerInvariant();

        // An earlier registration for this address that was never verified cannot have been used to sign in.
        // Replace it, so whoever registered first cannot keep a password on an address they do not own.
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null && !existing.EmailConfirmed)
            await userManager.DeleteAsync(existing);

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = false,
            DisplayName = request.DisplayName.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return BadRequest(new { message = string.Join(" ", result.Errors.Select(e => e.Description)) });

        await userManager.AddToRoleAsync(user, "Member");
        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.Id, Action = "AccountRegistered", EntityType = "User", EntityId = user.Id,
            Notes = "Member account registered; email verification pending.", CreatedAt = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync(cancellationToken);

        var sent = await TrySendCodeAsync(user, cancellationToken);
        return Accepted(new
        {
            requiresVerification = true,
            email = user.Email,
            message = sent
                ? $"We sent a 6-digit code to {user.Email}. Enter it below to finish creating your account."
                : "Your account was created, but we could not send the email. Choose “Send a new code” to try again."
        });
    }

    [HttpPost("verify-email")]
    [EnableRateLimiting("emailcode")]
    public async Task<ActionResult<object>> VerifyEmail(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
            return BadRequest(new { message = GenericCodeError });

        var result = await verification.VerifyAsync(user, request.Code);
        switch (result.Outcome)
        {
            case VerifyOutcome.Success:
                database.AuditLogs.Add(new AuditLog
                {
                    ActorUserId = user.Id, Action = "EmailVerified", EntityType = "User", EntityId = user.Id,
                    Notes = "Email address verified with a one-time code.", CreatedAt = DateTimeOffset.UtcNow
                });
                await database.SaveChangesAsync(cancellationToken);
                var verifiedRoles = await userManager.GetRolesAsync(user);
                if (MfaRolePolicy.RequiresMfa(verifiedRoles))
                    return Ok(new
                    {
                        requiresLogin = true,
                        email = user.Email,
                        message = "Your email is verified. Please sign in again to complete the required security check."
                    });
                return Ok(await tokenService.CreateResponseAsync(user));

            case VerifyOutcome.Expired:
                return BadRequest(new { message = "That code has expired. Choose “Send a new code”." });

            case VerifyOutcome.TooManyAttempts:
                return StatusCode(StatusCodes.Status429TooManyRequests,
                    new { message = "Too many incorrect attempts. Choose “Send a new code” to try again." });

            default:
                return BadRequest(new
                {
                    message = result.AttemptsRemaining > 0
                        ? $"That code is not correct. You have {result.AttemptsRemaining} attempt(s) left."
                        : GenericCodeError
                });
        }
    }

    [HttpPost("resend-code")]
    [EnableRateLimiting("emailcode")]
    public async Task<IActionResult> ResendCode(ResendCodeRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is not null && !user.EmailConfirmed)
            await TrySendCodeAsync(user, cancellationToken);

        // Same answer whether or not the address exists, so this endpoint cannot be used to discover accounts.
        return Ok(new { message = "If that account is waiting for verification, a new code is on its way. It can take a minute to arrive." });
    }

    [HttpPost("forgot-password")]
    [EnableRateLimiting("emailcode")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());

        // Always return the same response so callers cannot discover registered email addresses.
        if (user is null || !user.EmailConfirmed || !emailSender.CanSend)
            return Ok(new { message = GenericPasswordResetMessage });

        var frontendOrigin = configuration.GetSection("AllowedOrigins").Get<string[]>()?
            .FirstOrDefault(origin => Uri.TryCreate(origin, UriKind.Absolute, out var parsed)
                && (parsed.Scheme == Uri.UriSchemeHttps || parsed.IsLoopback));

        if (string.IsNullOrWhiteSpace(frontendOrigin))
        {
            logger.LogError("Password reset email cannot be sent because no valid AllowedOrigins frontend URL is configured.");
            return Ok(new { message = GenericPasswordResetMessage });
        }

        try
        {
            var identityToken = await userManager.GeneratePasswordResetTokenAsync(user);
            var token = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(identityToken));
            var resetUrl = $"{frontendOrigin.TrimEnd('/')}/#reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
            var name = string.IsNullOrWhiteSpace(user.DisplayName) ? "there" : user.DisplayName;
            var safeName = WebUtility.HtmlEncode(name);
            var safeUrl = WebUtility.HtmlEncode(resetUrl);
            const string subject = "Reset your Tholana password";
            var textBody =
                $"Hello {name},\n\n" +
                "We received a request to reset your Tholana password. Open the link below to choose a new password:\n\n" +
                $"{resetUrl}\n\n" +
                "This link expires in one hour and can only be used once. If you did not request a password reset, you can ignore this email. Your current password will remain unchanged.\n\n" +
                "Tholana";
            var htmlBody =
                $"<div style=\"font-family:Segoe UI,Arial,sans-serif;max-width:520px;margin:auto;padding:24px;color:#1f2937\">" +
                "<h2 style=\"margin:0 0 8px;color:#0f4c81\">Tholana</h2>" +
                $"<p>Hello {safeName},</p>" +
                "<p>We received a request to reset your Tholana password. Use the button below to choose a new password.</p>" +
                $"<p style=\"margin:24px 0\"><a href=\"{safeUrl}\" style=\"display:inline-block;background:#0f766e;color:#fff;text-decoration:none;padding:12px 20px;border-radius:8px;font-weight:700\">Reset my password</a></p>" +
                "<p>This link expires in one hour and can only be used once. If you did not request a password reset, you can ignore this email. Your current password will remain unchanged.</p>" +
                "<p style=\"font-size:13px;color:#64748b\">For your security, never share this link with anyone.</p></div>";

            await emailSender.SendAsync(user.Email!, subject, textBody, htmlBody, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not send a password reset email for user {UserId}.", user.Id);
        }

        return Ok(new { message = GenericPasswordResetMessage });
    }

    [HttpPost("reset-password")]
    [EnableRateLimiting("emailcode")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null || !user.EmailConfirmed)
            return BadRequest(new { message = InvalidPasswordResetMessage });

        string identityToken;
        try
        {
            identityToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (FormatException)
        {
            return BadRequest(new { message = InvalidPasswordResetMessage });
        }

        var result = await userManager.ResetPasswordAsync(user, identityToken, request.NewPassword);
        if (!result.Succeeded)
        {
            var passwordErrors = result.Errors
                .Where(error => error.Code.StartsWith("Password", StringComparison.Ordinal))
                .Select(error => error.Description)
                .ToArray();

            return BadRequest(new
            {
                message = passwordErrors.Length > 0
                    ? string.Join(" ", passwordErrors)
                    : InvalidPasswordResetMessage
            });
        }

        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.Id, Action = "PasswordReset", EntityType = "User", EntityId = user.Id,
            Notes = "Account password reset using a time-limited email link.", CreatedAt = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Password reset completed for user {UserId}.", user.Id);

        return Ok(new { message = "Your password has been reset. You can now sign in with your new password." });
    }

    [HttpPost("mfa/setup")]
    [EnableRateLimiting("emailcode")]
    public async Task<IActionResult> SetupMfa(MfaSetupRequest request)
    {
        var user = await GetMfaSetupUserAsync(request.Email, request.SetupToken);
        if (user is null)
            return Unauthorized(new { message = "This MFA setup session is invalid or has expired. Sign in again to restart setup." });

        var sharedKey = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrWhiteSpace(sharedKey))
        {
            var resetResult = await userManager.ResetAuthenticatorKeyAsync(user);
            if (!resetResult.Succeeded)
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "We could not start authenticator setup. Please sign in and try again." });
            sharedKey = await userManager.GetAuthenticatorKeyAsync(user);
        }

        if (string.IsNullOrWhiteSpace(sharedKey))
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "We could not create an authenticator setup key. Please try again." });

        var label = Uri.EscapeDataString($"Tholana:{user.Email}");
        var issuer = Uri.EscapeDataString("Tholana");
        var authenticatorUri =
            $"otpauth://totp/{label}?secret={Uri.EscapeDataString(sharedKey)}&issuer={issuer}&digits=6&period=30";

        return Ok(new
        {
            email = user.Email,
            sharedKey,
            authenticatorUri,
            message = "Add Tholana to your authenticator app, then enter the six-digit code to enable MFA."
        });
    }

    [HttpPost("mfa/enable")]
    [EnableRateLimiting("emailcode")]
    public async Task<IActionResult> EnableMfa(EnableMfaRequest request, CancellationToken cancellationToken)
    {
        var user = await GetMfaSetupUserAsync(request.Email, request.SetupToken);
        if (user is null)
            return Unauthorized(new { message = "This MFA setup session is invalid or has expired. Sign in again to restart setup." });

        var validCode = await userManager.VerifyTwoFactorTokenAsync(
            user,
            TokenOptions.DefaultAuthenticatorProvider,
            request.Code.Trim());

        if (!validCode)
            return BadRequest(new { message = "That authenticator code is not valid. Check your device clock and try the current code again." });

        var enabled = await userManager.SetTwoFactorEnabledAsync(user, true);
        if (!enabled.Succeeded)
            return BadRequest(new { message = "MFA could not be enabled. Please try again." });

        var recoveryCodes = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        await userManager.UpdateSecurityStampAsync(user);

        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.Id,
            Action = "MfaEnabled",
            EntityType = "User",
            EntityId = user.Id,
            Notes = "Authenticator-app multi-factor authentication enabled; recovery codes generated.",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync(cancellationToken);

        logger.LogInformation("MFA enabled for privileged user {UserId}.", user.Id);
        return Ok(new
        {
            message = "Multi-factor authentication is enabled. Save these recovery codes somewhere secure; they are shown only once.",
            recoveryCodes = recoveryCodes?.ToArray() ?? Array.Empty<string>()
        });
    }

    [HttpPost("login")]
    [EnableRateLimiting("emailcode")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(request.Email.Trim());
        if (user is null)
            return Unauthorized(new { message = "Incorrect password or email." });

        var signInResult = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (signInResult.IsLockedOut)
            return Unauthorized(new { message = "This account is temporarily locked. Try again later." });
        if (!signInResult.Succeeded)
            return Unauthorized(new { message = "Incorrect password or email." });

        if (!user.EmailConfirmed)
        {
            await TrySendCodeAsync(user, cancellationToken);
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                requiresVerification = true,
                email = user.Email,
                message = $"Please verify your email address. We sent a 6-digit code to {user.Email}."
            });
        }

        var roles = await userManager.GetRolesAsync(user);
        if (MfaRolePolicy.RequiresMfa(roles))
        {
            if (!user.TwoFactorEnabled)
            {
                var setupToken = await userManager.GenerateUserTokenAsync(
                    user,
                    TokenOptions.DefaultProvider,
                    "TholanaMfaSetup");

                return Ok(new
                {
                    requiresMfaSetup = true,
                    email = user.Email,
                    setupToken,
                    message = "Moderator and administrator accounts must enable multi-factor authentication before signing in."
                });
            }

            var code = request.MfaCode?.Trim();
            if (string.IsNullOrWhiteSpace(code))
                return Ok(new
                {
                    requiresMfaCode = true,
                    email = user.Email,
                    message = "Enter the six-digit code from your authenticator app, or use one of your recovery codes."
                });

            var validMfa = code.Length == 6 && code.All(char.IsDigit)
                ? await userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code)
                : (await userManager.RedeemTwoFactorRecoveryCodeAsync(user, code)).Succeeded;

            if (!validMfa)
                return Unauthorized(new
                {
                    requiresMfaCode = true,
                    message = "That authenticator or recovery code is incorrect or has already been used. Try again."
                });
        }

        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.Id,
            Action = "UserSignedIn",
            EntityType = "User",
            EntityId = user.Id,
            Notes = MfaRolePolicy.RequiresMfa(roles)
                ? "Successful sign-in with multi-factor authentication."
                : "Successful sign-in.",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync(cancellationToken);
        return Ok(await tokenService.CreateResponseAsync(user));
    }

    private async Task<AppUser?> GetMfaSetupUserAsync(string email, string setupToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(setupToken))
            return null;

        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null || !user.EmailConfirmed || user.TwoFactorEnabled)
            return null;

        var roles = await userManager.GetRolesAsync(user);
        if (!MfaRolePolicy.RequiresMfa(roles))
            return null;

        var validToken = await userManager.VerifyUserTokenAsync(
            user,
            TokenOptions.DefaultProvider,
            "TholanaMfaSetup",
            setupToken);

        return validToken ? user : null;
    }

    private async Task<bool> TrySendCodeAsync(AppUser user, CancellationToken cancellationToken)
    {
        try
        {
            return await verification.SendCodeAsync(user, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not send a verification email for user {UserId}.", user.Id);
            return false;
        }
    }
}
