using Glazion.Application.Features.Auth.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Auth.Commands.Refresh;

public sealed record RefreshCommand(string RefreshToken) : IRequest<Result<AuthTokensResult>>;
