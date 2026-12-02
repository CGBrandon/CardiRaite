using CardiRaite.Api.Dtos;
using FluentValidation;

namespace CardiRaite.Api.Validators;

// Validación para registrar un vehículo y solicitar ser conductor
// (Fase 0 — Cimientos).
public class RegistrarVehiculoDtoValidator : AbstractValidator<RegistrarVehiculoDto>
{
    public RegistrarVehiculoDtoValidator()
    {
        RuleFor(x => x.LicenciaVigente)
            .NotEmpty().WithMessage("La licencia de conducir es obligatoria.")
            .MaximumLength(50).WithMessage("La licencia no puede tener más de 50 caracteres.");

        RuleFor(x => x.NumeroPaseEstacionamiento)
            .NotEmpty().WithMessage("El número de pase de estacionamiento es obligatorio.")
            .MaximumLength(50).WithMessage("El pase no puede tener más de 50 caracteres.");

        RuleFor(x => x.Marca)
            .NotEmpty().WithMessage("La marca del vehículo es obligatoria.")
            .MaximumLength(50).WithMessage("La marca no puede tener más de 50 caracteres.");

        RuleFor(x => x.Modelo)
            .NotEmpty().WithMessage("El modelo del vehículo es obligatorio.")
            .MaximumLength(50).WithMessage("El modelo no puede tener más de 50 caracteres.");

        RuleFor(x => x.Anio)
            .InclusiveBetween(1980, 2030).WithMessage("El año del vehículo debe estar entre 1980 y 2030.");

        RuleFor(x => x.Color)
            .NotEmpty().WithMessage("El color del vehículo es obligatorio.")
            .MaximumLength(30).WithMessage("El color no puede tener más de 30 caracteres.");

        RuleFor(x => x.Placas)
            .NotEmpty().WithMessage("Las placas son obligatorias.")
            // Formato de placas mexicanas: 5 a 8 caracteres alfanuméricos (guiones y espacios opcionales).
            .Must(p =>
            {
                if (string.IsNullOrWhiteSpace(p)) return false;
                var clean = p.Replace("-", "").Replace(" ", "");
                return clean.Length >= 5 && clean.Length <= 8 && clean.All(char.IsLetterOrDigit);
            }).WithMessage("Las placas deben tener entre 5 y 8 caracteres alfanuméricos (guiones o espacios opcionales).");

        RuleFor(x => x.TarjetaCirculacion)
            .NotEmpty().WithMessage("La tarjeta de circulación es obligatoria.")
            .MaximumLength(50).WithMessage("La tarjeta de circulación no puede tener más de 50 caracteres.");

        RuleFor(x => x.AsientosPasajeros)
            .InclusiveBetween(1, 15).WithMessage("Los asientos para pasajeros deben estar entre 1 y 15.");
    }
}
