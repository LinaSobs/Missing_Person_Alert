using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Tholana.Api.Data;
using Tholana.Api.DTOs;
using Tholana.Api.Models;
using Tholana.Api.Services;
using Xunit;

namespace Tholana.Api.Tests;

public sealed class CaseReferenceTests
{
    [Fact]
    public void Generate_ReturnsAFormattedTholanaReference()
    {
        var reference = CaseReferenceGenerator.Generate();

        Assert.Matches(@"^MPA-\d{4}-[A-F0-9]{16}$", reference);
    }

    [Fact]
    public void Generate_ReturnsDifferentReferencesForNewReports()
    {
        var references = Enumerable.Range(0, 100)
            .Select(_ => CaseReferenceGenerator.Generate())
            .ToArray();

        Assert.Equal(references.Length, references.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void CaseReference_IsRequiredByModelValidation()
    {
        var report = new MissingPersonCase { CaseReference = string.Empty };
        var results = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(
            report,
            new ValidationContext(report),
            results,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.Contains(
            results,
            result => result.MemberNames.Contains(nameof(MissingPersonCase.CaseReference)));
    }

    [Fact]
    public void CaseReference_IsRequiredAndUniqueInEntityModel()
    {
        var options = new DbContextOptionsBuilder<TholanaDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        using var database = new TholanaDbContext(options);
        var entity = database.Model.FindEntityType(typeof(MissingPersonCase));
        Assert.NotNull(entity);

        var property = entity!.FindProperty(nameof(MissingPersonCase.CaseReference));
        Assert.NotNull(property);

        var referenceIndex = Assert.Single(
            entity.GetIndexes(),
            index => index.Properties.Any(
                indexedProperty => indexedProperty.Name == nameof(MissingPersonCase.CaseReference)));

        Assert.False(property!.IsNullable);
        Assert.Equal(30, property.GetMaxLength());
        Assert.True(referenceIndex.IsUnique);
    }

    [Fact]
    public void CurrentCaseContractsDoNotExposeExternalSapsCaseNumber()
    {
        Assert.Null(typeof(CreateMissingPersonRequest).GetProperty("SapsCaseNumber"));
        Assert.Null(typeof(MyCaseDto).GetProperty("SapsCaseNumber"));
        Assert.Null(typeof(ModeratorCaseDto).GetProperty("SapsCaseNumber"));
    }
}
