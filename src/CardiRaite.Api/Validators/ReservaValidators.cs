using CardiRaite.Api.Dtos;
using FluentValidation;

namespace CardiRaite.Api.Validators;

// Validación de reservas, calificaciones y reportes (Fase 0 — Cimientos).
public class CrearReservaDtoValidator : AbstractValidator<CrearReservaDto>
{
    public CrearReservaDtoValidator()
    {
        RuleFor(x => x.ViajeId)
            .GreaterThan(0).WithMessage("Debes elegir un viaje válido.");

        RuleFor(x => x.CantidadLugares)
            .InclusiveBetween(1, 10).WithMessage("Debes reservar entre 1 y 10 lugares.");
    }
}

public class CrearCalificacionDtoValidator : AbstractValidator<CrearCalificacionDto>
{
    public CrearCalificacionDtoValidator()
    {
        RuleFor(x => x.ViajeId)
            .GreaterThan(0).WithMessage("Debes elegir un viaje válido.");

        RuleFor(x => x.CalificadoId)
            .GreaterThan(0).WithMessage("Debes elegir a quién calificas.");

        RuleFor(x => x.Puntuacion)
            .InclusiveBetween(1, 5).WithMessage("La puntuación debe estar entre 1 y 5 estrellas.");
    }
}

public class CrearReporteDtoValidator : AbstractValidator<CrearReporteDto>
{
    public CrearReporteDtoValidator()
    {
        RuleFor(x => x.ReportadoId)
            .GreaterThan(0).WithMessage("Debes elegir a quién reportas.");

        RuleFor(x => x.Motivo)
            .NotEmpty().WithMessage("El motivo del reporte es obligatorio.")
            .MaximumLength(100).WithMessage("El motivo no puede tener más de 100 caracteres.");

        RuleFor(x => x.Descripcion)
            .NotEmpty().WithMessage("Describe lo que pasó, para que el administrador pueda revisarlo.")
            .MaximumLength(1000).WithMessage("La descripción no puede tener más de 1000 caracteres.");
    }
}
