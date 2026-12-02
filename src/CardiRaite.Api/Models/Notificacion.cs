using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Aviso dentro de la app: reserva recibida, confirmación,
// cancelación, aprobación de conductor, etc.
// (No es push real todavía: se consulta con GET /api/notificaciones.)
public class Notificacion
{
    public int Id { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    [Required, MaxLength(150)]
    public string Titulo { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Mensaje { get; set; } = string.Empty;

    public TipoNotificacion Tipo { get; set; } = TipoNotificacion.General;

    public int? ViajeId { get; set; }
    public Viaje? Viaje { get; set; }

    public bool Leida { get; set; } = false;

    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
