using FluentAssertions;
using Glazion.Domain.Entities;
using Glazion.Domain.Enums;
using Xunit;

namespace Glazion.Application.Tests.Domain;

public sealed class AppUserTests
{
    [Fact]
    public void Create_SetsDefaultActiveStatus()
    {
        var user = AppUser.Create("potter1", "Potter One", "hash");
        user.AccountStatus.Should().Be(AccountStatus.Active);
        user.Role.Should().Be(UserRole.User);
        user.IsActive.Should().BeTrue();
    }

    [Fact]
    public void SetStatus_Suspended_DisablesIsActive()
    {
        var user = AppUser.Create("potter1", "Potter One", "hash");
        user.SetStatus(AccountStatus.Suspended);
        user.IsActive.Should().BeFalse();
        user.AccountStatus.Should().Be(AccountStatus.Suspended);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_EmptyUsername_Throws(string username)
    {
        var act = () => AppUser.Create(username, "Name", "hash");
        act.Should().Throw<ArgumentException>();
    }
}
