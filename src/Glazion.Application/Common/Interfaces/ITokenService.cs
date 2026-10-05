using Glazion.Domain.Entities;

namespace Glazion.Application.Common.Interfaces;

public interface ITokenService
{
    string CreateAccessToken(AppUser user);
    string CreateRefreshToken();
    string HashToken(string token);
}
