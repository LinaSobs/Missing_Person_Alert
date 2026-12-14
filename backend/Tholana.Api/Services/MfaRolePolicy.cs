namespace Tholana.Api.Services;

public static class MfaRolePolicy
{
    public static bool RequiresMfa(IEnumerable<string>? roles) =>
        roles?.Any(role =>
            string.Equals(role, "Moderator", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(role, "Administrator", StringComparison.OrdinalIgnoreCase)) == true;
}
