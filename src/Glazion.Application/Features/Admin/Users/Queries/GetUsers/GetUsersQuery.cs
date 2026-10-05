using Glazion.Application.Common;
using Glazion.Application.Features.Admin.Users.DTOs;
using MediatR;

namespace Glazion.Application.Features.Admin.Users.Queries.GetUsers;

public sealed record GetUsersQuery(
    string? Cursor,
    int PageSize = 50) : IRequest<PagedResult<UserDto>>;
