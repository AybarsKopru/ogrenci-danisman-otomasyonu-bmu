using FluentValidation;
using StudentAdvisory.Application.Common;

namespace StudentAdvisory.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).Email().WithName("E-posta");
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

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator() => RuleFor(x => x.Email).Email().WithName("E-posta");
}

public sealed class ResendConfirmationRequestValidator : AbstractValidator<ResendConfirmationRequest>
{
    public ResendConfirmationRequestValidator() => RuleFor(x => x.Email).Email().WithName("E-posta");
}

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithName("Kullanıcı");
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2048).WithName("Bağlantı kodu");
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128).WithName("Yeni şifre");
    }
}

public sealed class ConfirmEmailRequestValidator : AbstractValidator<ConfirmEmailRequest>
{
    public ConfirmEmailRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithName("Kullanıcı");
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2048).WithName("Bağlantı kodu");
    }
}

public sealed class AcceptInvitationRequestValidator : AbstractValidator<AcceptInvitationRequest>
{
    public AcceptInvitationRequestValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithName("Kullanıcı");
        RuleFor(x => x.Token).NotEmpty().MaximumLength(2048).WithName("Bağlantı kodu");
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(128).WithName("Şifre");
    }
}
