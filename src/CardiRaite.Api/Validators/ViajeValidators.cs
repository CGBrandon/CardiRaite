using CardiRaite.Api.Dtos;
using FluentValidation;

namespace CardiRaite.Api.Validators;

// Validación para publicar un viaje (Fase 0 — Cimientos).
public class CrearViajeDtoValidator : AbstractValidator<CrearViajeDto>
{
    public CrearViajeDtoValidator()
    {
        RuleFor(x => x.VehiculoId)
            .GreaterThan(0).WithMessage("Debes elegir un vehículo válido.");

        RuleFor(x => x.Origen)
            .NotEmpty().WithMessage("El origen es obligatorio.")
            .MaximumLength(150).WithMessage("El origen no puede tener más de 150 caracteres.");

        RuleFor(x => x.Destino)
            .NotEmpty().WithMessage("El destino es obligatorio.")
            .MaximumLength(150).WithMessage("El destino no puede tener más de 150 caracteres.")
            // Uno de los extremos siempre es el campus UTTT; el otro es
            // la localidad. Origen y destino nunca pueden ser el mismo.
            .NotEqual(x => x.Origen).WithMessage("El origen y el destino no pueden ser el mismo lugar.");

        RuleFor(x => x.FechaHoraSalida)
            .GreaterThan(DateTime.UtcNow).WithMessage("La fecha y hora de salida deben ser en el futuro.");

        RuleFor(x => x.Aportacion)
            .InclusiveBetween(0, 200).WithMessage("La aportación debe estar entre $0 y $200 por pasajero.");

        RuleFor(x => x.LugaresTotales)
            .InclusiveBetween(1, 15).WithMessage("Los lugares deben estar entre 1 y 15.");
    }
}

// Validación para editar un viaje ya publicado.
public class EditarViajeDtoValidator : AbstractValidator<EditarViajeDto>
{
    public EditarViajeDtoValidator()
    {
        RuleFor(x => x.Origen)
            .NotEmpty().WithMessage("El origen es obligatorio.")
            .MaximumLength(150).WithMessage("El origen no puede tener más de 150 caracteres.");

        RuleFor(x => x.Destino)
            .NotEmpty().WithMessage("El destino es obligatorio.")
            .MaximumLength(150).WithMessage("El destino no puede tener más de 150 caracteres.")
            .NotEqual(x => x.Origen).WithMessage("El origen y el destino no pueden ser el mismo lugar.");

        RuleFor(x => x.FechaHoraSalida)
            .GreaterThan(DateTime.UtcNow).WithMessage("La fecha y hora de salida deben ser en el futuro.");

        RuleFor(x => x.Aportacion)
            .InclusiveBetween(0, 200).WithMessage("La aportación debe estar entre $0 y $200 por pasajero.");

        RuleFor(x => x.LugaresTotales)
            .InclusiveBetween(1, 15).WithMessage("Los lugares deben estar entre 1 y 15.");
    }
}
