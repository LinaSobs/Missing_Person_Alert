using Microsoft.AspNetCore.Identity;

namespace Tholana.Api.Models;

public sealed class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    // Email verification. Only a keyed hash of the 6-digit code is stored, never the code itself.
    public string? VerificationCodeHash { get; set; }
    public DateTimeOffset? VerificationCodeExpiresAt { get; set; }
    public int VerificationAttempts { get; set; }
    public DateTimeOffset? VerificationSentAt { get; set; }
}
