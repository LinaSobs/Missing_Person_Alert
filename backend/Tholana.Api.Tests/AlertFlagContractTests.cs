using System.ComponentModel.DataAnnotations;
using Tholana.Api.DTOs;
using Xunit;

namespace Tholana.Api.Tests;

public sealed class AlertFlagContractTests
{
    [Fact]
    public void FlagReasonIsRequired()
    {
        var request = new CreateAlertFlagRequest { Reason = string.Empty };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(request, new ValidationContext(request), results, true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(CreateAlertFlagRequest.Reason)));
    }

    [Fact]
    public void OptionalFlagNoteMayBeOmitted()
    {
        var request = new CreateAlertFlagRequest { Reason = "Other", Note = null };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(request, new ValidationContext(request), results, true);

        Assert.True(valid);
    }

    [Fact]
    public void FlagNoteCannotExceed350Characters()
    {
        var request = new CreateAlertFlagRequest { Reason = "Other", Note = new string('x', 351) };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(request, new ValidationContext(request), results, true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(CreateAlertFlagRequest.Note)));
    }

    [Fact]
    public void ModeratorResolutionOutcomeIsRequired()
    {
        var request = new ReviewAlertFlagRequest { Outcome = string.Empty };
        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(request, new ValidationContext(request), results, true);

        Assert.False(valid);
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(ReviewAlertFlagRequest.Outcome)));
    }
}
