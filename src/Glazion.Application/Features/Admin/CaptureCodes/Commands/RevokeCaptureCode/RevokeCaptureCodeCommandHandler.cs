using Glazion.Application.Common.Interfaces;
using Glazion.Domain.Common;
using Glazion.Domain.Entities;
using Glazion.Domain.Errors;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.RevokeCaptureCode;

public sealed class RevokeCaptureCodeCommandHandler(IGlazionDbContext db)
    : IRequestHandler<RevokeCaptureCodeCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(RevokeCaptureCodeCommand request, CancellationToken cancellationToken)
    {
        var code = await db.CaptureCodes.SingleOrDefaultAsync(c => c.Id == request.CaptureCodeId, cancellationToken);
        if (code is null) return Result.Failure<bool>(DomainErrors.CaptureCode.NotFound);
        if (!code.IsActive) return Result.Failure<bool>(DomainErrors.CaptureCode.AlreadyRevoked);

        code.Revoke(request.ActorId);
        db.AuditEvents.Add(AuditEvent.Create("CaptureCode", code.Id, request.ActorId, "Revoked"));
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success(true);
    }
}
