using FluentValidation;

namespace PracticePlatform.Application.Tenancy;

public sealed class CreateTenantRequestValidator : AbstractValidator<CreateTenantRequest>
{
    public CreateTenantRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .Length(3, 32)
            .Matches("^[a-zA-Z0-9][a-zA-Z0-9-]*[a-zA-Z0-9]$")
            .WithMessage("Tenant code must use only letters, digits or hyphens, and must not start or end with a hyphen.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);
    }
}
