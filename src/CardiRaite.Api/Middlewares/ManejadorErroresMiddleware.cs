using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Middlewares;

// Middleware de manejo global de errores (Fase 0 — Cimientos).
//
// Qué hace:
//  1. Genera un CorrelationId (Guid) por cada solicitud, lo guarda en
//     HttpContext.Items["CorrelationId"] y lo devuelve en el header
//     de respuesta X-Correlation-Id. Cuando un alumno reporta un error,
//     con ese código el equipo lo encuentra en los logs.
//  2. Atrapa TODAS las excepciones no controladas y devuelve siempre
//     el mismo JSON: { codigo, mensaje, correlationId }, en español.
//  3. NUNCA devuelve el stack trace ni detalles internos al cliente.
//     El detalle completo solo va a los logs (Serilog).
//
// Qué NO hace: no cambia las respuestas que los controladores ya
// devuelven (BadRequest, NotFound, Conflict con su mensaje). Esas
// siguen como están; la uniformización completa de todos los errores
// es trabajo de la Fase 3 (patrón Result<T>).
public class ManejadorErroresMiddleware
{
    private readonly RequestDelegate _siguiente;
    private readonly ILogger<ManejadorErroresMiddleware> _logger;

    // Opciones para serializar el error con nombres en camelCase
    // (codigo, mensaje, correlationId), como el resto de la API.
    private static readonly JsonSerializerOptions OpcionesJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ManejadorErroresMiddleware(RequestDelegate siguiente, ILogger<ManejadorErroresMiddleware> logger)
    {
        _siguiente = siguiente;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext contexto)
    {
        // CorrelationId: uno por solicitud, desde el primer middleware.
        var correlationId = Guid.NewGuid().ToString();
        contexto.Items["CorrelationId"] = correlationId;
        contexto.Response.Headers["X-Correlation-Id"] = correlationId;

        try
        {
            await _siguiente(contexto);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // Dos personas cambiaron el mismo dato al mismo tiempo
            // (por ejemplo, el último lugar de un viaje).
            _logger.LogWarning(ex, "Conflicto de concurrencia. CorrelationId: {CorrelationId}", correlationId);
            await EscribirErrorAsync(contexto, StatusCodes.Status409Conflict,
                "CONFLICTO_CONCURRENCIA",
                "Los datos cambiaron mientras los editabas. Vuelve a intentarlo.",
                correlationId);
        }
        catch (OperationCanceledException ex) when (contexto.RequestAborted.IsCancellationRequested)
        {
            // El cliente canceló la petición (cerró la app, perdió señal).
            // No es un error del servidor: solo se registra.
            _logger.LogInformation(ex, "Petición cancelada por el cliente. CorrelationId: {CorrelationId}", correlationId);
            throw;
        }
        catch (Exception ex)
        {
            // Error no esperado: se registra TODO en el log (con el
            // stack trace) y al cliente solo se le devuelve un mensaje
            // genérico en español. Nunca se filtra información interna.
            _logger.LogError(ex, "Error no controlado. CorrelationId: {CorrelationId}", correlationId);
            await EscribirErrorAsync(contexto, StatusCodes.Status500InternalServerError,
                "ERROR_INTERNO",
                "Ocurrió un error inesperado. Inténtalo de nuevo más tarde.",
                correlationId);
        }
    }

    private static async Task EscribirErrorAsync(HttpContext contexto, int statusCode,
        string codigo, string mensaje, string correlationId)
    {
        // Si la respuesta ya empezó a enviarse, ya no se puede
        // reescribir: no queda más que dejarla como está.
        if (contexto.Response.HasStarted) return;

        contexto.Response.Clear();
        contexto.Response.StatusCode = statusCode;
        contexto.Response.ContentType = "application/json; charset=utf-8";
        contexto.Response.Headers["X-Correlation-Id"] = correlationId;

        var cuerpo = JsonSerializer.Serialize(new
        {
            codigo,
            mensaje,
            correlationId
        }, OpcionesJson);

        await contexto.Response.WriteAsync(cuerpo);
    }
}
