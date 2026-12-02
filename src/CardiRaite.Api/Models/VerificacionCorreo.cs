using System.ComponentModel.DataAnnotations;

namespace CardiRaite.Api.Models;

// Código de verificación de correo (Fase 1).
// Cuando un alumno se registra, le llega un código de 6 dígitos a su
// correo institucional. Hasta que no lo escribe bien en la app, su
// cuenta no se activa y el login no le da token.
// El código NUNCA se guarda en texto: solo su hash SHA256, así ni
// leyendo la base se puede saber qué código es.
public class VerificacionCorreo
{
    public int Id { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    // Hash SHA256 del código, en hexadecimal (64 caracteres).
    [Required, MaxLength(64)]
    public string CodigoHash { get; set; } = string.Empty;

    // Para qué se generó el código. Hoy solo hay "Registro";
    // en el futuro puede haber "RecuperarContrasena", etc.
    [Required, MaxLength(50)]
    public string Proposito { get; set; } = "Registro";

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    // El código vence a los 15 minutos de creado.
    public DateTime FechaExpiracion { get; set; }

    // Intentos fallidos con este código. A los 5 fallos el código
    // queda invalidado y el alumno debe pedir uno nuevo.
    public int Intentos { get; set; } = 0;

    // true cuando el código ya se usó (bien) o quedó invalidado
    // por demasiados intentos. Un código usado no se puede reutilizar.
    public bool Usado { get; set; } = false;

    public DateTime? FechaUso { get; set; }
}
