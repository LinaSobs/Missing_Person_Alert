using Tholana.Api.Services;
using Xunit;

namespace Tholana.Api.Tests;

public sealed class MfaRolePolicyTests
{
    [Theory]
    [InlineData("Moderator")]
    [InlineData("Administrator")]
    [InlineData("moderator")]
    [InlineData("administrator")]
    public void RequiresMfa_ForModeratorAndAdministratorRoles(string role)
    {
        Assert.True(MfaRolePolicy.RequiresMfa([role]));
    }

    [Theory]
    [InlineData("Member")]
    [InlineData("Reporter")]
    [InlineData("")]
    public void DoesNotRequireMfa_ForOtherRoles(string role)
    {
        Assert.False(MfaRolePolicy.RequiresMfa([role]));
    }

    [Fact]
    public void DoesNotRequireMfa_WhenRoleCollectionIsNullOrEmpty()
    {
        Assert.False(MfaRolePolicy.RequiresMfa(null));
        Assert.False(MfaRolePolicy.RequiresMfa(Array.Empty<string>()));
    }
}
