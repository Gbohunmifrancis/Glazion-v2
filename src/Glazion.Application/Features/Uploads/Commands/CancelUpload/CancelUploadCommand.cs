using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Uploads.Commands.CancelUpload;

public sealed record CancelUploadCommand(Guid UploadId, Guid OwnerUserId) : IRequest<Result<bool>>;
