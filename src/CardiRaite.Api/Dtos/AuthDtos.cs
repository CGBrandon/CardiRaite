using System.ComponentModel.DataAnnotations;
using CardiRaite.Api.Models;

namespace CardiRaite.Api.Dtos;

// DTOs = objetos que entran y salen por la API.
// Nunca devolvemos la entidad Usuario tal cual, para no
// exponer el PasswordHash.

// Lo que manda el alumno al registrarse.
public record RegistroDto(
    [Required(ErrorMessage = "El nombre completo es obligatorio."), MaxLength(150, ErrorMessage = "El nombre completo no puede tener más de 150 caracteres.")] string NombreCompleto,
    [Required(ErrorMessage = "La matrícula es obligatoria."), MaxLength(20, ErrorMessage = "La matrícula no puede tener más de 20 caracteres.")] string Matricula,
    [Required(ErrorMessage = "El correo institucional es obligatorio."), EmailAddress(ErrorMessage = "El correo institucional no tiene un formato válido.")] string CorreoInstitucional,
    [Required(ErrorMessage = "La contraseña es obligatoria."), MinLength(8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres y al menos un número.")] string Password,
    [Required(ErrorMessage = "El número de teléfono es obligatorio."), MaxLength(20, ErrorMessage = "El teléfono no puede tener más de 20 caracteres.")] string Telefono,
    string? FotoPerfilUrl,
    string? ContactoEmergencia,
    [MaxLength(100, ErrorMessage = "La carrera no puede tener más de 100 caracteres.")] string? Carrera = null);

// Lo que manda al iniciar sesión.
public record LoginDto(
    [Required(ErrorMessage = "El correo institucional es obligatorio."), EmailAddress(ErrorMessage = "El correo institucional no tiene un formato válido.")] string CorreoInstitucional,
    [Required(ErrorMessage = "La contraseña es obligatoria.")] string Password);

// Lo que devuelve el registro AHORA (Fase 1): ya NO devuelve token.
// El alumno debe verificar su correo con el código de 6 dígitos antes
// de poder entrar. RequiereVerificacion siempre es true aquí.
public record RegistroRespuestaDto(
    string Mensaje,
    string CorreoInstitucional,
    bool RequiereVerificacion);

// Lo que manda el alumno para verificar su correo.
public record VerificarCorreoDto(
    [Required(ErrorMessage = "El correo institucional es obligatorio."), EmailAddress(ErrorMessage = "El correo institucional no tiene un formato válido.")] string CorreoInstitucional,
    [Required(ErrorMessage = "El código es obligatorio.")] string Codigo);

// Lo que manda el alumno para pedir que le reenvíen el código.
public record ReenviarCodigoDto(
    [Required(ErrorMessage = "El correo institucional es obligatorio."), EmailAddress(ErrorMessage = "El correo institucional no tiene un formato válido.")] string CorreoInstitucional);

// Lo que devuelve el login/registro: token + datos básicos.
public record AuthRespuestaDto(
    string? Token,
    int UsuarioId,
    string NombreCompleto,
    string CorreoInstitucional,
    RolUsuario Rol,
    EstadoConductor EstadoConductor);

// Perfil público (sin contraseña).
public record UsuarioDto(
    int Id,
    string NombreCompleto,
    string Matricula,
    string CorreoInstitucional,
    string Telefono,
    string? FotoPerfilUrl,
    string? ContactoEmergencia,
    RolUsuario Rol,
    EstadoConductor EstadoConductor,
    bool Suspendido,
    double PromedioCalificacion,
    string? Carrera = null,
    // Verificación de correo (Fase 1): el perfil muestra el sello
    // "Correo verificado ✓" cuando es true.
    bool CorreoVerificado = false,
    string? LicenciaVigente = null,
    string? NumeroPaseEstacionamiento = null);
