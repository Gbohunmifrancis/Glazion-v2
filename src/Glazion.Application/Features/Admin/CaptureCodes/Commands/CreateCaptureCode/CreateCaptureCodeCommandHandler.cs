using System.Security.Cryptography;
using System.Text;
using Glazion.Application.Common.Interfaces;
using Glazion.Application.Features.Admin.CaptureCodes.DTOs;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Enums;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.CreateCaptureCode;

public sealed class CreateCaptureCodeCommandHandler(IGlazionDbContext db)
    : IRequestHandler<CreateCaptureCodeCommand, Result<CaptureCodeDto>>
{
    public async Task<Result<CaptureCodeDto>> Handle(CreateCaptureCodeCommand request, CancellationToken cancellationToken)
    {
        var userExists = await db.Users.AnyAsync(
            u => u.Id == request.AssignedUserId && u.Role == UserRole.User && u.AccountStatus == AccountStatus.Active,
            cancellationToken);

        if (!userExists)
            return Result.Failure<CaptureCodeDto>(DomainErrors.User.NotFound);

        var plainCode = GeneratePlainCode();
        var codeHash = HashCode(plainCode);
        var maskedSuffix = plainCode[^4..];

        var entity = CaptureCode.Create(
            plainCode,
            codeHash,
            maskedSuffix,
            request.AssignedUserId,
            request.LabelPrefix,
            request.InstructionVersionId,
            request.DefaultTileVariantId,
            request.ExpiresAt);

        db.CaptureCodes.Add(entity);
        db.AuditEvents.Add(AuditEvent.Create("CaptureCode", entity.Id, request.ActorId, "Created"));
        await db.SaveChangesAsync(cancellationToken);

        var assignedUser = await db.Users.AsNoTracking()
            .SingleAsync(u => u.Id == request.AssignedUserId, cancellationToken);

        return Result.Success(new CaptureCodeDto(
            entity.Id,
            plainCode,  // Shown only once
            maskedSuffix,
            entity.AssignedUserId,
            assignedUser.Username,
            entity.LabelPrefix,
            entity.IsActive,
            entity.CreatedAt,
            entity.ExpiresAt,
            entity.RevokedAt,
            RecipeCount: 0));
    }

    private static string GeneratePlainCode()
    {
        var part1 = RandomNumberGenerator.GetInt32(100_000, 999_999);
        var part2 = RandomNumberGenerator.GetInt32(1_000, 9_999);
        return $"GLZ-{part1}-{part2}";
    }

    private static string HashCode(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code))).ToLowerInvariant();
}
