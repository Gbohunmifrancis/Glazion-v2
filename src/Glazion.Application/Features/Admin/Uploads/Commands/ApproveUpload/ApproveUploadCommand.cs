using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.Uploads.Commands.ApproveUpload;

public sealed record ApproveUploadCommand(Guid UploadId, Guid ReviewerUserId, string? Note) : IRequest<Result<bool>>;
