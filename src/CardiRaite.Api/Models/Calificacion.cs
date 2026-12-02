using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Calificación mutua al terminar el viaje: el pasajero califica
// al conductor y el conductor califica a sus pasajeros. De 1 a 5.
public class Calificacion
{
    public int Id { get; set; }

    public int ViajeId { get; set; }
    public Viaje Viaje { get; set; } = null!;

    // Quien califica.
    public int CalificadorId { get; set; }
    public Usuario Calificador { get; set; } = null!;

    // Quien recibe la calificación.
    public int CalificadoId { get; set; }
    public Usuario Calificado { get; set; } = null!;

    [Range(1, 5)]
    public int Puntuacion { get; set; }

    [MaxLength(500)]
    public string? Comentario { get; set; }

    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
