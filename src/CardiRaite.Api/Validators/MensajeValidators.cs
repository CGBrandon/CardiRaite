using CardiRaite.Api.Dtos;
using FluentValidation;

namespace CardiRaite.Api.Validators;

// Validación de mensajes del chat de un viaje (Fase 0 — Cimientos).
public class CrearMensajeDtoValidator : AbstractValidator<CrearMensajeDto>
{
    public CrearMensajeDtoValidator()
    {
        RuleFor(x => x.ViajeId)
            .GreaterThan(0).WithMessage("Debes elegir un viaje válido.");

        RuleFor(x => x.Texto)
            .NotEmpty().WithMessage("El mensaje no puede estar vacío.")
            .MaximumLength(1000).WithMessage("El mensaje no puede tener más de 1000 caracteres.");
    }
}
