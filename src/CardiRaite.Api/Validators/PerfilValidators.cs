using CardiRaite.Api.Dtos;
using FluentValidation;

namespace CardiRaite.Api.Validators;

public class ActualizarPerfilDtoValidator : AbstractValidator<ActualizarPerfilDto>
{
    public ActualizarPerfilDtoValidator()
    {
        RuleFor(x => x.NombreCompleto)
            .MaximumLength(150).WithMessage("El nombre completo no puede tener más de 150 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.NombreCompleto));

        RuleFor(x => x.Telefono)
            .MaximumLength(20).WithMessage("El teléfono no puede tener más de 20 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Telefono));

        RuleFor(x => x.Carrera)
            .MaximumLength(120).WithMessage("La carrera no puede tener más de 120 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Carrera));

        RuleFor(x => x.ContactoEmergencia)
            .MaximumLength(150).WithMessage("El contacto de emergencia no puede tener más de 150 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.ContactoEmergencia));
    }
}
