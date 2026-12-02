using System.ComponentModel.DataAnnotations;
using CardiRaite.Api.Models;

namespace CardiRaite.Api.Dtos;

// Registrar vehículo + documentos para solicitar ser conductor.
public record RegistrarVehiculoDto(
    [Required(ErrorMessage = "La licencia de conducir es obligatoria."), MaxLength(50)] string LicenciaVigente,
    [Required(ErrorMessage = "El número de pase de estacionamiento es obligatorio."), MaxLength(50)] string NumeroPaseEstacionamiento,
    [Required(ErrorMessage = "La marca del vehículo es obligatoria."), MaxLength(50)] string Marca,
    [Required(ErrorMessage = "El modelo del vehículo es obligatorio."), MaxLength(50)] string Modelo,
    [Range(1980, 2030, ErrorMessage = "El año del vehículo debe estar entre 1980 y 2030.")] int Anio,
    [Required(ErrorMessage = "El color del vehículo es obligatorio."), MaxLength(30)] string Color,
    [Required(ErrorMessage = "Las placas son obligatorias."), MaxLength(15)] string Placas,
    [Required(ErrorMessage = "La tarjeta de circulación es obligatoria."), MaxLength(50)] string TarjetaCirculacion,
    [Range(1, 15, ErrorMessage = "Los asientos para pasajeros deben estar entre 1 y 15.")] int AsientosPasajeros);

// Lo que ve el admin al revisar conductores pendientes.
public record ConductorPendienteDto(
    int UsuarioId,
    string NombreCompleto,
    string Matricula,
    string CorreoInstitucional,
    string? LicenciaVigente,
    string? NumeroPaseEstacionamiento,
    string VehiculoDescripcion,
    string Placas,
    EstadoConductor Estado,
    string? Carrera = null);
