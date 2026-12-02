using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Dtos;

// Lo que manda el alumno al escribir un mensaje en el chat de un viaje.
public record CrearMensajeDto(
    [Required(ErrorMessage = "Debes elegir un viaje válido.")] int ViajeId,
    int? ReservaId,
    [Required(ErrorMessage = "El mensaje no puede estar vacío."), MaxLength(1000, ErrorMessage = "El mensaje no puede tener más de 1000 caracteres.")] string Texto);

// Un mensaje del chat de un viaje, con el nombre y la foto de quien lo escribió.
// Nunca se devuelve el teléfono del remitente.
public record MensajeDto(
    int Id,
    int RemitenteId,
    string RemitenteNombre,
    string Texto,
    DateTime Fecha,
    bool EsMio,
    string? RemitenteFotoUrl,
    string? RemitenteCarrera = null);
