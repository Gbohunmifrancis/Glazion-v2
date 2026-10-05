using FluentValidation;

namespace Glazion.Application.Features.Admin.CaptureCodes.Commands.CreateCaptureCode;

public sealed class CreateCaptureCodeCommandValidator : AbstractValidator<CreateCaptureCodeCommand>
{
    public CreateCaptureCodeCommandValidator()
    {
        RuleFor(x => x.AssignedUserId).NotEmpty();
        RuleFor(x => x.LabelPrefix).MaximumLength(64).When(x => x.LabelPrefix is not null);
        RuleFor(x => x.ExpiresAt).GreaterThan(DateTimeOffset.UtcNow)
            .When(x => x.ExpiresAt.HasValue)
            .WithMessage("ExpiresAt must be in the future.");
    }
}
