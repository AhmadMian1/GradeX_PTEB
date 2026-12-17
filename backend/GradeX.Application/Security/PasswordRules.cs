using FluentValidation;

namespace GradeX.Application.Security;

public static class PasswordRules
{
    public const int MinLength = 10;

    public static IRuleBuilderOptions<T, string> StrongPassword<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty()
        .MinimumLength(MinLength).WithMessage($"Use at least {MinLength} characters.")
        .MaximumLength(128).WithMessage("Use at most 128 characters.")
        .Must(p => p is null || p.Any(char.IsUpper)).WithMessage("Include an uppercase letter.")
        .Must(p => p is null || p.Any(char.IsLower)).WithMessage("Include a lowercase letter.")
        .Must(p => p is null || p.Any(char.IsDigit)).WithMessage("Include a number.")
        .Must(p => p is null || p.Any(c => !char.IsLetterOrDigit(c))).WithMessage("Include a symbol.");
}
