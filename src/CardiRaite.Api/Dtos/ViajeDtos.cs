using System.ComponentModel.DataAnnotations;
using CardiRaite.Api.Models;

namespace CardiRaite.Api.Dtos;

// Crear un viaje (lo manda el conductor).
public record CrearViajeDto(
    [Required(ErrorMessage = "Debes elegir un vehículo válido.")] int VehiculoId,
    [Required(ErrorMessage = "El origen es obligatorio."), MaxLength(150, ErrorMessage = "El origen no puede tener más de 150 caracteres.")] string Origen,
    [Required(ErrorMessage = "El destino es obligatorio."), MaxLength(150, ErrorMessage = "El destino no puede tener más de 150 caracteres.")] string Destino,
    [Required(ErrorMessage = "La fecha y hora de salida son obligatorias.")] DateTime FechaHoraSalida,
    [Range(0, 200, ErrorMessage = "La aportación debe estar entre $0 y $200 por pasajero.")] decimal Aportacion,
    [Range(1, 15, ErrorMessage = "Los lugares deben estar entre 1 y 15.")] int LugaresTotales,
    TipoViaje Tipo,
    string? DiasRecurrentes,
    DateTime? FechaFinRecurrencia);

// Fecha de salida del viaje de regreso (origen y destino invertidos).
public record CrearViajeRegresoDto(
    [Required(ErrorMessage = "La fecha y hora de salida son obligatorias.")] DateTime FechaHoraSalida);

// Editar un viaje ya publicado (solo su conductor, ver ViajesController).
public record EditarViajeDto(
    [Required(ErrorMessage = "El origen es obligatorio."), MaxLength(150, ErrorMessage = "El origen no puede tener más de 150 caracteres.")] string Origen,
    [Required(ErrorMessage = "El destino es obligatorio."), MaxLength(150, ErrorMessage = "El destino no puede tener más de 150 caracteres.")] string Destino,
    [Required(ErrorMessage = "La fecha y hora de salida son obligatorias.")] DateTime FechaHoraSalida,
    [Range(0, 200, ErrorMessage = "La aportación debe estar entre $0 y $200.")] decimal Aportacion,
    [Range(1, 15, ErrorMessage = "Los lugares deben estar entre 1 y 15.")] int LugaresTotales);

// Lo que devuelve la búsqueda de viajes.
public record ViajeDto(
    int Id,
    int ConductorId,
    string ConductorNombre,
    string VehiculoDescripcion,
    string Origen,
    string Destino,
    DateTime FechaHoraSalida,
    decimal Aportacion,
    int LugaresTotales,
    int LugaresDisponibles,
    TipoViaje Tipo,
    string? DiasRecurrentes,
    EstadoViaje Estado,
    double PromedioConductor,
    string? ConductorFotoUrl);
