using FluentAssertions;
using Glazion.Domain.Entities;
using Xunit;

namespace Glazion.Application.Tests.Domain;

public sealed class CaptureCodeTests
{
    private static CaptureCode CreateCode() => CaptureCode.Create(
        "GLZ-123456-1234", "abc123hash", "1234",
        Guid.NewGuid(), null, null, null, null);

    [Fact]
    public void Create_IsActiveByDefault()
    {
        var code = CreateCode();
        code.IsActive.Should().BeTrue();
        code.IsEffectivelyActive.Should().BeTrue();
    }

    [Fact]
    public void Revoke_SetsInactiveAndRecordsRevoker()
    {
        var code = CreateCode();
        var adminId = Guid.NewGuid();
        code.Revoke(adminId);
        code.IsActive.Should().BeFalse();
        code.RevokedByUserId.Should().Be(adminId);
        code.RevokedAt.Should().NotBeNull();
        code.IsEffectivelyActive.Should().BeFalse();
    }

    [Fact]
    public void IsEffectivelyActive_FalseWhenExpired()
    {
        var code = CaptureCode.Create(
            "GLZ-123456-1234", "abc123hash", "1234",
            Guid.NewGuid(), null, null, null,
            expiresAt: DateTimeOffset.UtcNow.AddMinutes(-1));
        code.IsEffectivelyActive.Should().BeFalse();
    }
}
