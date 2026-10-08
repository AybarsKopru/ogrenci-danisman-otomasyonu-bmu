using FluentValidation;

namespace StudentAdvisory.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256).WithName("E-posta");
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128).WithName("Şifre");
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().MaximumLength(128).WithName("Mevcut şifre");

        // Uzunluk/karmaşıklık kuralları Identity tarafından uygulanır (tek yerde tanımlı kalsın diye).
        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .MaximumLength(128)
            .NotEqual(x => x.CurrentPassword).WithMessage("Yeni şifre mevcut şifreyle aynı olamaz.")
            .WithName("Yeni şifre");
    }
}
