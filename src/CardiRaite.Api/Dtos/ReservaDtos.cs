using CardiRaite.Api.Models;

namespace CardiRaite.Api.Dtos;

public record CrearReservaDto(int ViajeId, int CantidadLugares = 1);

public record ReservaDto(
    int Id,
    int ViajeId,
    string Origen,
    string Destino,
    DateTime FechaHoraSalida,
    string ConductorNombre,
    int CantidadLugares,
    EstadoReserva Estado,
    DateTime FechaReserva);

// Calificación mutua (1 a 5).
public record CrearCalificacionDto(
    int ViajeId,
    int CalificadoId,
    int Puntuacion,
    string? Comentario);

// Reporte de conducta indebida.
public record CrearReporteDto(
    int ReportadoId,
    int? ViajeId,
    string Motivo,
    string Descripcion);
