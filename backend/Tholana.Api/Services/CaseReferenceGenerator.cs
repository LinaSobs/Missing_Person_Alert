namespace Tholana.Api.Services;

/// <summary>
/// Creates the application-owned reference for a newly submitted Tholana report.
/// This is not an SAPS case number.
/// </summary>
public static class CaseReferenceGenerator
{
    public static string Generate()
    {
        // A 64-bit random suffix makes accidental collisions extremely unlikely.
        // The database also enforces a unique index on CaseReference.
        var suffix = Guid.NewGuid().ToString("N")[..16].ToUpperInvariant();
        return $"MPA-{DateTime.UtcNow:yyyy}-{suffix}";
    }
}
