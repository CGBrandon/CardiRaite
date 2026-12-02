using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Mensaje dentro del chat de un viaje: solo pueden escribir
// el conductor y los pasajeros con reserva Solicitada o Activa.
// No se guardan teléfonos aquí; el remitente se identifica
// por su nombre en la respuesta de la API.
public class Mensaje
{
    public int Id { get; set; }

    public int ViajeId { get; set; }
    public Viaje Viaje { get; set; } = null!;

    // Reserva a la que se refiere el mensaje, si aplica.
    // Es opcional: un mensaje puede ser solo del viaje.
    public int? ReservaId { get; set; }
    public Reserva? Reserva { get; set; }

    public int RemitenteId { get; set; }
    public Usuario Remitente { get; set; } = null!;

    [Required, MaxLength(1000)]
    public string Texto { get; set; } = string.Empty;

    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
