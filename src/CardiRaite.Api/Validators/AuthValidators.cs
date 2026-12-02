using CardiRaite.Api.Dtos;
using FluentValidation;

namespace CardiRaite.Api.Validators;

// Validación de registro y login (Fase 0 — Cimientos).
// Estos validadores se ejecutan automáticamente en el servidor
// ANTES de que el controlador haga nada. El frontend también
// valida para ayudar, pero la que protege es esta.
// Las DataAnnotations de los DTOs se mantienen; FluentValidation
// convive con ellas y añade las reglas que aquellas no expresan.
public class RegistroDtoValidator : AbstractValidator<RegistroDto>
{
    public RegistroDtoValidator()
    {
        RuleFor(x => x.NombreCompleto)
            .NotEmpty().WithMessage("El nombre completo es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre completo no puede tener más de 150 caracteres.");

        RuleFor(x => x.Matricula)
            .NotEmpty().WithMessage("La matrícula es obligatoria.")
            .MaximumLength(20).WithMessage("La matrícula no puede tener más de 20 caracteres.");

        RuleFor(x => x.CorreoInstitucional)
            .NotEmpty().WithMessage("El correo institucional es obligatorio.")
            .EmailAddress().WithMessage("El correo institucional no tiene un formato válido.")
            .MaximumLength(150).WithMessage("El correo no puede tener más de 150 caracteres.");

        // Fase 0: la contraseña sube de mínimo 6 a mínimo 8 caracteres
        // y debe tener al menos un número. Las cuentas demo
        // (Admin123*, Ana123*, Carlos123*) ya cumplen esta regla.
        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("La contraseña es obligatoria.")
            .MinimumLength(8).WithMessage("La contraseña debe tener al menos 8 caracteres.")
            .Matches("[0-9]").WithMessage("La contraseña debe tener al menos un número.");

        RuleFor(x => x.Telefono)
            .NotEmpty().WithMessage("El número de teléfono es obligatorio.")
            .MaximumLength(20).WithMessage("El teléfono no puede tener más de 20 caracteres.");
    }
}

public class LoginDtoValidator : AbstractValidator<LoginDto>
{
    public LoginDtoValidator()
    {
        RuleFor(x => x.CorreoInstitucional)
            .NotEmpty().WithMessage("El correo institucional es obligatorio.")
            .EmailAddress().WithMessage("El correo institucional no tiene un formato válido.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("La contraseña es obligatoria.");
    }
}

// Verificación de correo (Fase 1): el código es exactamente
// 6 dígitos numéricos (se admiten ceros a la izquierda, ej. 042781).
public class VerificarCorreoDtoValidator : AbstractValidator<VerificarCorreoDto>
{
    public VerificarCorreoDtoValidator()
    {
        RuleFor(x => x.CorreoInstitucional)
            .NotEmpty().WithMessage("El correo institucional es obligatorio.")
            .EmailAddress().WithMessage("El correo institucional no tiene un formato válido.");

        RuleFor(x => x.Codigo)
            .NotEmpty().WithMessage("El código es obligatorio.")
            .Matches(@"^\d{6}$").WithMessage("El código debe tener exactamente 6 dígitos.");
    }
}

public class ReenviarCodigoDtoValidator : AbstractValidator<ReenviarCodigoDto>
{
    public ReenviarCodigoDtoValidator()
    {
        RuleFor(x => x.CorreoInstitucional)
            .NotEmpty().WithMessage("El correo institucional es obligatorio.")
            .EmailAddress().WithMessage("El correo institucional no tiene un formato válido.");
    }
}
