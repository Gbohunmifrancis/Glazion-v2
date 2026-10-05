using FluentValidation;
using Glazion.Application.Features.Uploads.Options;
using Microsoft.Extensions.Options;

namespace Glazion.Application.Features.Uploads.Commands.CreateUpload;

public sealed class CreateUploadCommandValidator : AbstractValidator<CreateUploadCommand>
{
    public CreateUploadCommandValidator(IOptions<UploadPolicyOptions> optionsAccessor)
    {
        var options = optionsAccessor.Value;
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.ContentType)
            .NotEmpty()
            .Must(ct => options.AllowedContentTypes.Contains(ct, StringComparer.OrdinalIgnoreCase))
            .WithMessage($"Content type must be one of: {string.Join(", ", options.AllowedContentTypes)}");
        RuleFor(x => x.SizeBytes).GreaterThan(0).LessThanOrEqualTo(options.MaxBytes)
            .WithMessage(ct => $"File size must be between 1 and {options.MaxBytes} bytes.");
        RuleFor(x => x.CaptureCodeId).NotEmpty();
        RuleFor(x => x.OwnerUserId).NotEmpty();
    }
}
