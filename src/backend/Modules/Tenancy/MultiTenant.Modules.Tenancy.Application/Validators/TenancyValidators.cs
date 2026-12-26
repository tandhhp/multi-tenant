using FluentValidation;
using MultiTenant.Modules.Tenancy.Application.Services;

namespace MultiTenant.Modules.Tenancy.Application.Validators;

public sealed class CreateTenantRequestValidator : AbstractValidator<CreateTenantRequest>
{
    public CreateTenantRequestValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty()
            .MaximumLength(64)
            .Matches("^[a-z0-9-]+$")
            .WithMessage("Code must contain only lowercase letters, digits, and hyphens.");

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.DefaultLocale)
            .NotEmpty()
            .Must(l => l is "vi-VN" or "en-US")
            .WithMessage("Supported locales are vi-VN and en-US.");

        RuleFor(x => x.PrimaryDomain)
            .MaximumLength(255)
            .When(x => !string.IsNullOrWhiteSpace(x.PrimaryDomain));
    }
}

public sealed class UpdateTenantRequestValidator : AbstractValidator<UpdateTenantRequest>
{
    public UpdateTenantRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.DefaultLocale)
            .NotEmpty()
            .Must(l => l is "vi-VN" or "en-US");

        RuleFor(x => x.RowVersion)
            .NotEmpty();
    }
}

public sealed class AddTenantDomainRequestValidator : AbstractValidator<AddTenantDomainRequest>
{
    public AddTenantDomainRequestValidator()
    {
        RuleFor(x => x.Domain)
            .NotEmpty()
            .MaximumLength(255)
            .Matches("^[a-zA-Z0-9.-]+(:[0-9]+)?$");
    }
}
