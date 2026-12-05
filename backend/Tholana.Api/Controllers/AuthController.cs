using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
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
    ILogger<AuthController> logger) : ControllerBase
{
    private const string GenericCodeError = "That code is incorrect or has expired. Request a new code and try again.";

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

    [HttpPost("login")]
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

        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = user.Id, Action = "UserSignedIn", EntityType = "User", EntityId = user.Id,
            Notes = "Successful sign-in.", CreatedAt = DateTimeOffset.UtcNow
        });
        await database.SaveChangesAsync(cancellationToken);
        return Ok(await tokenService.CreateResponseAsync(user));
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
