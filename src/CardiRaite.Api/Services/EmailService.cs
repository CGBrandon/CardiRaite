using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Logging;

namespace CardiRaite.Api.Services;

// Envía el correo con el código de verificación de 6 dígitos (Fase 1).
// Usa SmtpClient de .NET, sin paquetes NuGet nuevos.
// Configuración en appsettings.json, sección "Smtp" (Host, Puerto,
// Usuario, Clave, Remitente, NombreRemitente, UsarSsl).
//
// MODO DESARROLLO: si no hay Host configurado (vacío), NO se envía
// nada por correo: el código se escribe en el log con Serilog para
// poder probarlo en local. El código SOLO se loguea en este modo;
// cuando hay SMTP real configurado, el código no se escribe en
// ningún log, por seguridad.
// Si estamos fuera de Development y no hay SMTP, devuelve false y
// el controlador responde 503 CORREO_NO_CONFIGURADO.
public interface IEmailService
{
    Task<bool> EnviarCodigoVerificacionAsync(string correo, string nombre, string codigo);
}

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, IWebHostEnvironment env, ILogger<EmailService> logger)
    {
        _config = config;
        _env = env;
        _logger = logger;
    }

    public async Task<bool> EnviarCodigoVerificacionAsync(string correo, string nombre, string codigo)
    {
        var host = _config["Smtp:Host"];
        var puerto = int.TryParse(_config["Smtp:Puerto"], out var p) ? p : 587;
        var usuario = _config["Smtp:Usuario"];
        var clave = _config["Smtp:Clave"];
        var remitente = _config["Smtp:Remitente"];
        var nombreRemitente = _config["Smtp:NombreRemitente"] ?? "Cardi Raite";
        var usarSsl = bool.TryParse(_config["Smtp:UsarSsl"], out var ssl) ? ssl : true;

        // Sin SMTP configurado: modo desarrollo (código en el log) o
        // error en producción. NUNCA se loguea el código cuando hay
        // SMTP real: solo aquí, donde no se envía nada.
        if (string.IsNullOrWhiteSpace(host))
        {
            if (_env.IsDevelopment())
            {
                _logger.LogWarning(
                    "MODO DESARROLLO — código de verificación para {Correo}: {Codigo}",
                    correo, codigo);
                return true;
            }

            _logger.LogError(
                "No se pudo enviar el código de verificación a {Correo}: no hay SMTP configurado fuera de Development.",
                correo);
            return false;
        }

        try
        {
            using var cliente = new SmtpClient(host, puerto)
            {
                EnableSsl = usarSsl,
                Credentials = new NetworkCredential(usuario, clave)
            };
            using var mensaje = new MailMessage
            {
                From = new MailAddress(remitente ?? usuario ?? "noreply@ejemplo.com", nombreRemitente),
                Subject = "Tu código de verificación — Cardi Raite",
                Body = $"Hola {nombre},\n\n" +
                       $"Tu código de verificación de Cardi Raite es: {codigo}\n\n" +
                       "Escríbelo en la app para activar tu cuenta. El código vence en 15 minutos.\n" +
                       "Si no pediste este código, ignora este correo.\n\n" +
                       "Cardi Raite — Viaja con tus compañeros de la UTTT",
                IsBodyHtml = false
            };
            mensaje.To.Add(correo);
            await cliente.SendMailAsync(mensaje);
            _logger.LogInformation("Código de verificación enviado a {Correo}.", correo);
            return true;
        }
        catch (Exception ex)
        {
            // No se loguea el código: solo el correo y el error.
            _logger.LogError(ex, "Error al enviar el código de verificación a {Correo}.", correo);
            return false;
        }
    }
}
