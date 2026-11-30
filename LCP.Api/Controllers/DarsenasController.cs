using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using LCP.Api.Data;
using LCP.Api.Hubs;
using LCP.Shared.Constants;
using LCP.Shared.DTOs;
using LCP.Shared.Enums;

namespace LCP.Api.Controllers;

/// <summary>
/// CONTROLADOR: Gestión de Dársenas y Muelle de Patio Logístico
/// =============================================================
/// CONSIGNAS ACADÉMICAS CUBIERTAS:
/// - Control de muelles de carga, descarga y cross-docking del Centro de Transferencia (Santa Rosa, La Pampa).
/// - Notificaciones en tiempo real vía WebSockets mediante SignalR (IHubContext<PatioHub>).
/// - Cálculo dinámico de ocupación volumétrica (m³) sumando lotes de inventario alojados.
/// - Control de acceso por Roles (RBAC: Administrador y Operador autorizados a cambiar estados).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DarsenasController : ControllerBase
{
    private readonly LcpDbContext _db;
    private readonly IHubContext<PatioHub> _patioHub;

    public DarsenasController(LcpDbContext db, IHubContext<PatioHub> patioHub)
    {
        _db = db;
        _patioHub = patioHub;
    }

    /// <summary>
    /// FUNCIONALIDAD: Obtener el estado consolidado de las 6 dársenas del centro logístico.
    /// IMPLEMENTACIÓN EN CÓDIGO:
    /// 1. Consulta las dársenas físicas ordenadas por número junto a su cliente arrendatario (Eager Loading con Include).
    /// 2. Realiza un GroupBy en LotesInventario para sumar el volumen total (m³) ocupado actualmente por dársena.
    /// 3. Mapea la información al DTO transferible consumido tanto por LCP.Web MVC como por LCP.Mobile Blazor.
    /// </summary>
    [HttpGet]
    [AllowAnonymous] // Permite visualización pública/anónima del mapa de patio en la pantalla principal
    public async Task<ActionResult<List<DarsenaDto>>> GetDarsenas()
    {
        var darsenas = await _db.Darsenas
            .Include(d => d.ClienteAlquilerActual)
            .OrderBy(d => d.NumeroDarsena)
            .ToListAsync();

        var ocupaciones = await _db.LotesInventario
            .GroupBy(l => l.DarsenaId)
            .Select(g => new { DarsenaId = g.Key, VolumenOcupado = g.Sum(l => l.VolumenM3) })
            .ToDictionaryAsync(x => x.DarsenaId, x => x.VolumenOcupado);

        var dtos = darsenas.Select(d => new DarsenaDto
        {
            Id = d.Id,
            NumeroDarsena = d.NumeroDarsena,
            Codigo = d.Codigo,
            CapacidadMaximaPallets = d.CapacidadMaximaPallets,
            CapacidadMaximaM3 = d.CapacidadMaximaM3,
            EstadoActual = d.EstadoActual,
            ClienteAlquilerActualId = d.ClienteAlquilerActualId,
            ClienteRazonSocial = d.ClienteAlquilerActual?.RazonSocial,
            DetalleOperacionActual = d.DetalleOperacionActual,
            ProximoTurnoHora = d.ProximoTurnoHora,
            ProximoTurnoDetalle = d.ProximoTurnoDetalle,
            VolumenOcupadoM3 = ocupaciones.GetValueOrDefault(d.Id, 0m)
        }).ToList();

        return Ok(dtos);
    }

    /// <summary>
    /// FUNCIONALIDAD: Obtener detalle técnico individual de una dársena específica por ID.
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<DarsenaDto>> GetDarsena(int id)
    {
        var d = await _db.Darsenas
            .Include(d => d.ClienteAlquilerActual)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (d == null) return NotFound();

        decimal ocupado = await _db.LotesInventario
            .Where(l => l.DarsenaId == id)
            .SumAsync(l => (decimal?)l.VolumenM3) ?? 0m;

        return Ok(new DarsenaDto
        {
            Id = d.Id,
            NumeroDarsena = d.NumeroDarsena,
            Codigo = d.Codigo,
            CapacidadMaximaPallets = d.CapacidadMaximaPallets,
            CapacidadMaximaM3 = d.CapacidadMaximaM3,
            EstadoActual = d.EstadoActual,
            ClienteAlquilerActualId = d.ClienteAlquilerActualId,
            ClienteRazonSocial = d.ClienteAlquilerActual?.RazonSocial,
            DetalleOperacionActual = d.DetalleOperacionActual,
            ProximoTurnoHora = d.ProximoTurnoHora,
            ProximoTurnoDetalle = d.ProximoTurnoDetalle,
            VolumenOcupadoM3 = ocupado
        });
    }

    /// <summary>
    /// FUNCIONALIDAD: Cambio de Estado Operativo de Dársena (Libre, Ocupada, Mantenimiento, Reservada)
    /// IMPLEMENTACIÓN EN CÓDIGO & TIEMPO REAL:
    /// 1. Valida permisos del usuario con rol 'Operador' o 'Administrador' (RBAC).
    /// 2. Actualiza el estado en la base de datos relacional y persiste los cambios en EF Core.
    /// 3. Emite un evento SignalR ("DarsenaActualizada") vía WebSocket hacia TODOS los clientes conectados
    ///    (pantalla de monitoreo web y app móvil), refrescando la vista sin recargar la página.
    /// </summary>
    [HttpPut("{id}/estado")]
    [Authorize(Roles = "Operador,Administrador")]
    public async Task<ActionResult<DarsenaDto>> ActualizarEstado(int id, [FromBody] ActualizarEstadoDarsenaDto dto)
    {
        var darsena = await _db.Darsenas
            .Include(d => d.ClienteAlquilerActual)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (darsena == null) return NotFound();

        darsena.EstadoActual = dto.NuevoEstado;
        if (dto.DetalleOperacion != null)
        {
            darsena.DetalleOperacionActual = dto.DetalleOperacion;
        }

        if (dto.NuevoEstado == EstadoDarsena.Libre)
        {
            darsena.DetalleOperacionActual = "Disponible ahora";
        }

        await _db.SaveChangesAsync();

        var darsenaDto = new DarsenaDto
        {
            Id = darsena.Id,
            NumeroDarsena = darsena.NumeroDarsena,
            Codigo = darsena.Codigo,
            CapacidadMaximaPallets = darsena.CapacidadMaximaPallets,
            CapacidadMaximaM3 = darsena.CapacidadMaximaM3,
            EstadoActual = darsena.EstadoActual,
            ClienteAlquilerActualId = darsena.ClienteAlquilerActualId,
            ClienteRazonSocial = darsena.ClienteAlquilerActual?.RazonSocial,
            DetalleOperacionActual = darsena.DetalleOperacionActual,
            ProximoTurnoHora = darsena.ProximoTurnoHora,
            ProximoTurnoDetalle = darsena.ProximoTurnoDetalle
        };

        // Transmisión reactiva en tiempo real por SignalR hacia Web y Móvil
        await _patioHub.Clients.All.SendAsync("DarsenaActualizada", darsenaDto);

        return Ok(darsenaDto);
    }
}
