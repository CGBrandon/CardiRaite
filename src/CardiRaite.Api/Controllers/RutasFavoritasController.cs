using System.Security.Claims;
using CardiRaite.Api.Data;
using CardiRaite.Api.Dtos;
using CardiRaite.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CardiRaite.Api.Controllers;

// Rutas favoritas de un alumno: atajos para buscar rápido
// los trayectos que usa siempre (por ejemplo, su casa al campus).
// La ruta es explícita con guion (api/rutas-favoritas) porque el
// nombre del controlador (RutasFavoritas) no lleva guion y el
// frontend llama a /api/rutas-favoritas.
[ApiController]
[Route("api/rutas-favoritas")]
[Authorize(Policy = "UsuarioNoAdministrador")]
public class RutasFavoritasController : ControllerBase
{
    private readonly CardiRaiteDbContext _db;
    public RutasFavoritasController(CardiRaiteDbContext db) => _db = db;
    private int MiId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // GET api/rutas-favoritas — Solo las mías.
    [HttpGet]
    public async Task<IActionResult> MisRutas()
    {
        var lista = await _db.RutasFavoritas
            .Where(r => r.UsuarioId == MiId)
            .OrderBy(r => r.Origen).ThenBy(r => r.Destino)
            .Select(r => new RutaFavoritaDto(r.Id, r.Origen, r.Destino))
            .ToListAsync();
        return Ok(lista);
    }

    // POST api/rutas-favoritas — Guardar una ruta.
    // No se puede duplicar la misma combinación origen + destino.
    [HttpPost]
    public async Task<IActionResult> Crear(CrearRutaFavoritaDto dto)
    {
        var origen = dto.Origen.Trim();
        var destino = dto.Destino.Trim();
        if (string.IsNullOrWhiteSpace(origen) || string.IsNullOrWhiteSpace(destino))
            return BadRequest("El origen y el destino no pueden estar vacíos.");

        var origenNormalizado = origen.ToLower();
        var destinoNormalizado = destino.ToLower();
        if (await _db.RutasFavoritas.AnyAsync(r => r.UsuarioId == MiId
            && r.Origen.ToLower() == origenNormalizado
            && r.Destino.ToLower() == destinoNormalizado))
            return BadRequest("Ya tienes esa ruta guardada en tus favoritas.");

        var ruta = new RutaFavorita { UsuarioId = MiId, Origen = origen, Destino = destino };
        _db.RutasFavoritas.Add(ruta);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(MisRutas), new { }, new RutaFavoritaDto(ruta.Id, ruta.Origen, ruta.Destino));
    }

    // DELETE api/rutas-favoritas/5 — Borrar una de mis rutas.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        var ruta = await _db.RutasFavoritas.FindAsync(id);
        if (ruta == null) return NotFound();
        if (ruta.UsuarioId != MiId) return Forbid();
        _db.RutasFavoritas.Remove(ruta);
        await _db.SaveChangesAsync();
        return Ok(new { mensaje = "Ruta favorita eliminada." });
    }
}
