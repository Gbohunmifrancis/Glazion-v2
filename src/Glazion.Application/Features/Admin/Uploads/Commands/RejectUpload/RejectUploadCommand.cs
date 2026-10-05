using Glazion.Domain.Common;
using MediatR;

namespace Glazion.Application.Features.Admin.Uploads.Commands.RejectUpload;

public sealed record RejectUploadCommand(Guid UploadId, Guid ReviewerUserId, string Reason) : IRequest<Result<bool>>;
