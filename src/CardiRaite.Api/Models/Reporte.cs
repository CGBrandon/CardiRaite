using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Reporte de una conducta indebida. Lo atiende el administrador,
// que puede suspender la cuenta reportada.
public class Reporte
{
    public int Id { get; set; }

    public int ReportanteId { get; set; }
    public Usuario Reportante { get; set; } = null!;

    public int ReportadoId { get; set; }
    public Usuario Reportado { get; set; } = null!;

    public int? ViajeId { get; set; }
    public Viaje? Viaje { get; set; }

    [Required, MaxLength(100)]
    public string Motivo { get; set; } = string.Empty;

    [Required, MaxLength(1000)]
    public string Descripcion { get; set; } = string.Empty;

    public EstadoReporte Estado { get; set; } = EstadoReporte.Pendiente;

    // Lo que decidió el admin al resolverlo (opcional).
    [MaxLength(500)]
    public string? ResolucionAdmin { get; set; }

    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}
