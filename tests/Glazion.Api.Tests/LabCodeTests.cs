using Glazion.Api.Data;
using Glazion.Api.Domain;
using Glazion.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Api.Tests;

public sealed class LabCodeFormatTests
{
    [Fact]
    public void Formats_participant_base_and_three_digit_recipe()
    {
        Assert.Equal("A03-B1", LabCode.Base("A03", 1));
        Assert.Equal("A03-B2-009", LabCode.Recipe("A03", 2, 9));
        Assert.Equal("B02-B12-045", LabCode.Recipe("B02", 12, 45));
        Assert.Equal("A03-B1-999", LabCode.Recipe("A03", 1, 999));
    }

    [Theory]
    [InlineData("A03", true)]
    [InlineData("Z99", true)]
    [InlineData("a03", false)]
    [InlineData("A3", false)]
    [InlineData("AA03", false)]
    [InlineData("A003", false)]
    public void Validates_participant_codes(string code, bool valid) => Assert.Equal(valid, LabCode.IsValidParticipant(code));

    [Fact]
    public void Parses_recipe_codes_case_insensitively_and_rejects_malformed_ones()
    {
        Assert.True(LabCode.TryParseRecipe("a03-b2-009", out var p, out var b, out var r));
        Assert.Equal(("A03", 2, 9), (p, b, r));
        Assert.Equal("A03-B2-009", LabCode.NormalizeRecipe(" a03-b2-009 "));
        Assert.True(LabCode.TryParseBase("A03-B12", out _, out var baseNumber));
        Assert.Equal(12, baseNumber);
        foreach (var bad in new[] { "A03-B2-9", "A03-B2-0009", "A03-B0-001", "A03-B2-000", "A03-2-001", "A03B2-001", "", "A03-B2-001-x" })
            Assert.False(LabCode.TryParseRecipe(bad, out _, out _, out _), bad);
        Assert.Throws<ArgumentOutOfRangeException>(() => LabCode.Recipe("A03", 1, 1000));
    }
}

public sealed class LabCodeServiceTests
{
    private static GlazionDbContext NewDb() => new(new DbContextOptionsBuilder<GlazionDbContext>().UseInMemoryDatabase("labcodes-" + Guid.NewGuid()).Options);
    private static readonly MaterialRow[] Base = [new("Potash feldspar", 40, "%"), new("Silica", 30, "%"), new("Whiting", 20, "%"), new("Kaolin", 10, "%")];

    private static async Task<AppUser> UserAsync(GlazionDbContext db, string? participant)
    {
        var user = new AppUser { Id = Guid.NewGuid(), Username = "u" + Guid.NewGuid().ToString("N")[..6], ParticipantCode = participant, Role = UserRole.User };
        db.Users.Add(user); await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Base_numbers_and_recipe_numbers_are_issued_in_order_with_three_digit_codes()
    {
        await using var db = NewDb();
        var service = new LabCodeService(db);
        var owner = await UserAsync(db, "A03");
        var b1 = await service.RegisterBaseAsync(owner, "Original base", null, Base, null, null, owner.Id, CancellationToken.None);
        var b2 = await service.RegisterBaseAsync(owner, "Base + rutile", null, Base, "A03-B1", "Original base + 2% rutile", owner.Id, CancellationToken.None);
        Assert.Equal(("A03-B1", 1), (b1.Code, b1.BaseNumber));
        Assert.Equal(("A03-B2", 2, b1.Id), (b2.Code, b2.BaseNumber, b2.DerivedFromBaseId));

        var r1 = await service.RegisterVariationAsync(b1, "0.1% cobalt", null, [new("Cobalt carbonate", 0.1m, "%")], owner.Id, CancellationToken.None);
        var r2 = await service.RegisterVariationAsync(b1, "0.2% cobalt", null, [new("Cobalt carbonate", 0.2m, "%")], owner.Id, CancellationToken.None);
        var other = await service.RegisterVariationAsync(b2, "plain", null, [], owner.Id, CancellationToken.None);
        Assert.Equal("A03-B1-001", r1.Code);
        Assert.Equal("A03-B1-002", r2.Code);
        Assert.Equal("A03-B2-001", other.Code);           // numbering is per base
        Assert.Contains("\"baseCode\":\"A03-B1\"", r1.RecipeJson);
        Assert.Contains("Cobalt carbonate", r1.RecipeJson);
    }

    [Fact]
    public async Task Numbers_are_never_reused_after_a_failed_or_deactivated_test()
    {
        await using var db = NewDb();
        var service = new LabCodeService(db);
        var owner = await UserAsync(db, "A03");
        var b1 = await service.RegisterBaseAsync(owner, "Base", null, Base, null, null, owner.Id, CancellationToken.None);
        var r1 = await service.RegisterVariationAsync(b1, "one", null, [], owner.Id, CancellationToken.None);
        r1.IsActive = false; r1.OutcomeNote = "failed: crawled"; await db.SaveChangesAsync();
        var r2 = await service.RegisterVariationAsync(b1, "two", null, [], owner.Id, CancellationToken.None);
        Assert.Equal("A03-B1-002", r2.Code);
        Assert.Equal("A03-B1-001", (await db.Recipes.SingleAsync(x => x.Id == r1.Id)).Code); // still assigned to the failed test
    }

    [Fact]
    public async Task Base_is_full_at_999_variations()
    {
        await using var db = NewDb();
        var service = new LabCodeService(db);
        var owner = await UserAsync(db, "A03");
        var b1 = await service.RegisterBaseAsync(owner, "Base", null, Base, null, null, owner.Id, CancellationToken.None);
        db.Recipes.Add(new Recipe { Id = Guid.NewGuid(), Name = "last", BaseGlazeId = b1.Id, RecipeNumber = 999, Code = "A03-B1-999" }); await db.SaveChangesAsync();
        var ex = await Assert.ThrowsAsync<LabCodeException>(() => service.RegisterVariationAsync(b1, "overflow", null, [], owner.Id, CancellationToken.None));
        Assert.Equal(("base_full", 409), (ex.Code, ex.StatusCode));
    }

    [Fact]
    public async Task Participant_codes_are_required_unique_and_frozen_once_bases_exist()
    {
        await using var db = NewDb();
        var service = new LabCodeService(db);
        var nobody = await UserAsync(db, null);
        var ex = await Assert.ThrowsAsync<LabCodeException>(() => service.RegisterBaseAsync(nobody, "Base", null, Base, null, null, nobody.Id, CancellationToken.None));
        Assert.Equal("participant_code_missing", ex.Code);

        await service.AssignParticipantCodeAsync(nobody, "a04", CancellationToken.None);
        Assert.Equal("A04", nobody.ParticipantCode);
        await db.SaveChangesAsync();
        var another = await UserAsync(db, null);
        Assert.Equal("participant_code_taken", (await Assert.ThrowsAsync<LabCodeException>(() => service.AssignParticipantCodeAsync(another, "A04", CancellationToken.None))).Code);
        Assert.Equal("invalid_participant_code", (await Assert.ThrowsAsync<LabCodeException>(() => service.AssignParticipantCodeAsync(another, "A4", CancellationToken.None))).Code);

        await service.RegisterBaseAsync(nobody, "Base", null, Base, null, null, nobody.Id, CancellationToken.None);
        Assert.Equal("participant_code_in_use", (await Assert.ThrowsAsync<LabCodeException>(() => service.AssignParticipantCodeAsync(nobody, "A05", CancellationToken.None))).Code);
    }

    [Fact]
    public async Task Derived_base_requires_a_change_note_and_an_existing_parent()
    {
        await using var db = NewDb();
        var service = new LabCodeService(db);
        var owner = await UserAsync(db, "A03");
        await service.RegisterBaseAsync(owner, "Base", null, Base, null, null, owner.Id, CancellationToken.None);
        Assert.Equal("change_note_required", (await Assert.ThrowsAsync<LabCodeException>(() => service.RegisterBaseAsync(owner, "B2", null, Base, "A03-B1", null, owner.Id, CancellationToken.None))).Code);
        Assert.Equal("base_not_found", (await Assert.ThrowsAsync<LabCodeException>(() => service.RegisterBaseAsync(owner, "B2", null, Base, "A03-B9", "x", owner.Id, CancellationToken.None))).Code);
        Assert.Equal("invalid_unit", (await Assert.ThrowsAsync<LabCodeException>(() => service.RegisterBaseAsync(owner, "B2", null, [new("Silica", 1, "cups")], null, null, owner.Id, CancellationToken.None))).Code);
    }

    [Fact]
    public void Combine_sums_shared_materials_and_appends_new_ones()
    {
        var full = LabCodeService.Combine(Base, [new("Silica", 5, "%"), new("Rutile", 2, "%")]);
        Assert.Equal(35, full.Single(x => x.RawName == "Silica").Amount);
        Assert.Equal(2, full.Single(x => x.RawName == "Rutile").Amount);
        Assert.Equal(5, full.Count);
    }
}
