using Glazion.Application.Features.Auth.DTOs;
using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Auth.Commands.Login;

public sealed record LoginCommand(string Username, string Password) : IRequest<Result<LoginResult>>;
