using System.Security.Claims;
using CardiRaite.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificacionesController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    public NotificacionesController(CardiRaiteDbContext db) => _db = db;
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // GET api/notificaciones — Mis avisos, los nuevos primero.
    [HttpGet]
    public async Task<IActionResult> MisNotificaciones()
    {
        var lista = await _db.Notificaciones
            .Where(n => n.UsuarioId == MiId)
            .OrderByDescending(n => n.Fecha)
            .Take(100)
            .Select(n => new { n.Id, n.Titulo, n.Mensaje, n.Tipo, n.ViajeId, n.Leida, n.Fecha })
            .ToListAsync();
        return Ok(lista);
    }

    // GET api/notificaciones/no-leidas — Contador para el badge de la PWA.
    [HttpGet("no-leidas")]
    public async Task<IActionResult> NoLeidas()
        => Ok(new { cantidad = await _db.Notificaciones.CountAsync(n => n.UsuarioId == MiId && !n.Leida) });

    // POST api/notificaciones/5/leer — Marcar una como leída.
    [HttpPost("{id:int}/leer")]
    public async Task<IActionResult> Leer(int id)
    {
        var n = await _db.Notificaciones.FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == MiId);
        if (n == null) return NotFound();
        n.Leida = true;
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Notificación leída." });
    }
}
