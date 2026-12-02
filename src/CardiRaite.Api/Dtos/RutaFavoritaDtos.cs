using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Dtos;

// Lo que manda el alumno al guardar una ruta favorita.
public record CrearRutaFavoritaDto(
    [Required, MaxLength(150)] string Origen,
    [Required, MaxLength(150)] string Destino);

// Una ruta favorita guardada.
public record RutaFavoritaDto(
    int Id,
    string Origen,
    string Destino);
