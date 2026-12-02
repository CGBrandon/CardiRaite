using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Un alumno de la UTTT. Nace como Pasajero.
// Si registra vehículo y el admin lo aprueba, pasa a Conductor.
public class Usuario
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Matricula { get; set; } = string.Empty;

    // Correo institucional. Se valida en el registro contra
    // AllowedEmailDomains en appsettings.json (por defecto uttt.edu.mx,
    // hay que confirmar el dominio exacto con la universidad).
    [Required, MaxLength(150)]
    public string CorreoInstitucional { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Telefono { get; set; } = string.Empty;

    // Carrera que estudia el alumno (opcional). Se muestra en su
    // credencial de perfil y en la lista de pasajeros del conductor,
    // para que los compañeros sepan con quién viajan.
    [MaxLength(100)]
    public string? Carrera { get; set; }

    [MaxLength(500)]
    public string? FotoPerfilUrl { get; set; }

    // Contacto de emergencia: opcional. Se le envían los datos del
    // viaje (según el PDF) si el pasajero lo tiene registrado.
    [MaxLength(150)]
    public string? ContactoEmergencia { get; set; }

    // NUNCA se guarda la contraseña en texto: aquí va el hash
    // generado con PasswordHasher de ASP.NET Core.
    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public RolUsuario Rol { get; set; } = RolUsuario.Pasajero;

    // Datos de conductor (solo se llenan si solicita ser conductor).
    [MaxLength(50)]
    public string? LicenciaVigente { get; set; }

    [MaxLength(50)]
    public string? NumeroPaseEstacionamiento { get; set; }

    public EstadoConductor EstadoConductor { get; set; } = EstadoConductor.SinSolicitud;

    // El admin puede suspender una cuenta por incumplir los términos.
    public bool Suspendido { get; set; } = false;

    // Verificación de correo (Fase 1): true cuando el alumno ya
    // escribió bien el código de 6 dígitos que le llegó a su correo
    // institucional. Sin esto, el login no entrega token.
    public bool CorreoVerificado { get; set; } = false;

    // Cuándo se verificó el correo (null si aún no).
    public DateTime? FechaVerificacionCorreo { get; set; }

    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;

    // Relaciones
    public ICollection<VerificacionCorreo> VerificacionesCorreo { get; set; } = new List<VerificacionCorreo>();
    public ICollection<Vehiculo> Vehiculos { get; set; } = new List<Vehiculo>();
    public ICollection<Viaje> ViajesComoConductor { get; set; } = new List<Viaje>();
    public ICollection<Reserva> Reservas { get; set; } = new List<Reserva>();
    public ICollection<Notificacion> Notificaciones { get; set; } = new List<Notificacion>();
}
