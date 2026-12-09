using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    // Entradas y salidas de insumos. Cada movimiento actualiza la existencia del insumo.
    // Los movimientos funcionan como historial: no se editan; si hubo un error se elimina
    // (lo que revierte su efecto) y se registra de nuevo.
    [Authorize(Roles = "administrador,operador")]
    [Route("api/[controller]")]
    [ApiController]
    public class MovimientoInventarioController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        // Valores permitidos por CK_MovInv_tipo en la base de datos
        private static readonly string[] TiposValidos = { "entrada", "salida" };

        public MovimientoInventarioController(ArkaDbContext context)
        {
            _context = context;
        }

        // GET: api/MovimientoInventario
        // Filtros opcionales: ?idInsumo=3&tipo=salida&desde=2026-12-01&hasta=2026-12-31&idPedido=2
        [HttpGet]
        public async Task<ActionResult<List<MovimientoInventarioDto>>> GetMovimientos(
            [FromQuery] int? idInsumo, [FromQuery] string? tipo,
            [FromQuery] DateTime? desde, [FromQuery] DateTime? hasta, [FromQuery] int? idPedido)
        {
            var consulta = _context.MovimientoInventarios.AsNoTracking().AsQueryable();

            if (idInsumo.HasValue) consulta = consulta.Where(m => m.IdInsumo == idInsumo.Value);
            if (idPedido.HasValue) consulta = consulta.Where(m => m.IdPedido == idPedido.Value);
            if (!string.IsNullOrWhiteSpace(tipo))
            {
                var t = tipo.Trim().ToLowerInvariant();
                consulta = consulta.Where(m => m.Tipo == t);
            }
            if (desde.HasValue) consulta = consulta.Where(m => m.Fecha >= desde.Value.Date);
            if (hasta.HasValue) consulta = consulta.Where(m => m.Fecha < hasta.Value.Date.AddDays(1));

            return await consulta
                .OrderByDescending(m => m.Fecha)
                .Select(m => new MovimientoInventarioDto
                {
                    IdMovimiento = m.IdMovimiento,
                    IdInsumo = m.IdInsumo,
                    Insumo = m.IdInsumoNavigation.Nombre,
                    IdUsuario = m.IdUsuario,
                    Usuario = m.IdUsuarioNavigation.Nombre,
                    IdPedido = m.IdPedido,
                    Tipo = m.Tipo,
                    Cantidad = m.Cantidad,
                    Fecha = m.Fecha,
                    Motivo = m.Motivo
                })
                .ToListAsync();
        }

        // GET: api/MovimientoInventario/5
        [HttpGet("{id}")]
        public async Task<ActionResult<MovimientoInventarioDto>> GetMovimiento(int id)
        {
            var dto = await _context.MovimientoInventarios
                .AsNoTracking()
                .Where(m => m.IdMovimiento == id)
                .Select(m => new MovimientoInventarioDto
                {
                    IdMovimiento = m.IdMovimiento,
                    IdInsumo = m.IdInsumo,
                    Insumo = m.IdInsumoNavigation.Nombre,
                    IdUsuario = m.IdUsuario,
                    Usuario = m.IdUsuarioNavigation.Nombre,
                    IdPedido = m.IdPedido,
                    Tipo = m.Tipo,
                    Cantidad = m.Cantidad,
                    Fecha = m.Fecha,
                    Motivo = m.Motivo
                })
                .FirstOrDefaultAsync();

            if (dto == null) return NotFound();
            return dto;
        }

        // POST: api/MovimientoInventario  -> registra una entrada o salida y actualiza la existencia
 
        [HttpPost]
        public async Task<ActionResult<MovimientoInventarioDto>> PostMovimiento(MovimientoInventarioDto dto)
        {
            var tipo = dto.Tipo.Trim().ToLowerInvariant();
            if (!TiposValidos.Contains(tipo))
                return BadRequest("Tipo no válido. Use: entrada o salida.");

            var insumo = await _context.Insumos.FindAsync(dto.IdInsumo);
            if (insumo == null) return BadRequest("El insumo indicado no existe.");

            if (dto.IdPedido.HasValue && !await _context.Pedidos.AnyAsync(p => p.IdPedido == dto.IdPedido.Value))
                return BadRequest("El pedido indicado no existe.");

            var idUsuario = ObtenerIdUsuario();
            if (idUsuario == null) return Unauthorized("No se pudo identificar al usuario del token.");

            if (tipo == "salida" && insumo.Existencia < dto.Cantidad)
                return Conflict($"Existencia insuficiente de '{insumo.Nombre}': hay {insumo.Existencia} {insumo.UnidadMedida} y se intenta sacar {dto.Cantidad}.");

            insumo.Existencia += tipo == "entrada" ? dto.Cantidad : -dto.Cantidad;

            var movimiento = new MovimientoInventario
            {
                IdInsumo = dto.IdInsumo,
                IdUsuario = idUsuario.Value,
                IdPedido = dto.IdPedido,
                Tipo = tipo,
                Cantidad = dto.Cantidad,
                Fecha = DateTime.Now,
                Motivo = string.IsNullOrWhiteSpace(dto.Motivo) ? null : dto.Motivo.Trim()
            };

            _context.MovimientoInventarios.Add(movimiento);
            // Un solo SaveChanges: el movimiento y la nueva existencia se guardan juntos o no se guarda nada.
            await _context.SaveChangesAsync();

            var respuesta = new MovimientoInventarioDto
            {
                IdMovimiento = movimiento.IdMovimiento,
                IdInsumo = movimiento.IdInsumo,
                Insumo = insumo.Nombre,
                IdUsuario = movimiento.IdUsuario,
                IdPedido = movimiento.IdPedido,
                Tipo = movimiento.Tipo,
                Cantidad = movimiento.Cantidad,
                Fecha = movimiento.Fecha,
                Motivo = movimiento.Motivo,
                ExistenciaResultante = insumo.Existencia,
                BajoMinimo = insumo.Existencia < insumo.ExistenciaMinima
            };

            return CreatedAtAction(nameof(GetMovimiento), new { id = movimiento.IdMovimiento }, respuesta);
        }

        // DELETE: api/MovimientoInventario/5  -> anula un movimiento y revierte su efecto en la existencia
        [Authorize(Roles = "administrador")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteMovimiento(int id)
        {
            var movimiento = await _context.MovimientoInventarios.FindAsync(id);
            if (movimiento == null) return NotFound();

            var insumo = await _context.Insumos.FindAsync(movimiento.IdInsumo);
            if (insumo == null) return NotFound("El insumo del movimiento ya no existe.");

            if (movimiento.Tipo == "entrada")
            {
                if (insumo.Existencia < movimiento.Cantidad)
                    return Conflict("No se puede anular la entrada: la existencia actual quedaría negativa.");
                insumo.Existencia -= movimiento.Cantidad;
            }
            else
            {
                insumo.Existencia += movimiento.Cantidad;
            }

            _context.MovimientoInventarios.Remove(movimiento);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private int? ObtenerIdUsuario()
        {
            var valor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(valor, out var id) ? id : null;
        }
    }

    public class MovimientoInventarioDto
    {
        public int IdMovimiento { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Indique un insumo válido.")]
        public int IdInsumo { get; set; }

        // Opcional: pedido que originó la salida
        public int? IdPedido { get; set; }

        [Required, StringLength(10)]
        public string Tipo { get; set; } = null!;

        [Range(0.01, 99999999.99, ErrorMessage = "La cantidad debe ser mayor que 0.")]
        public decimal Cantidad { get; set; }

        [StringLength(200)]
        public string? Motivo { get; set; }

        // Solo de lectura (se llenan en las respuestas)
        public string? Insumo { get; set; }
        public int IdUsuario { get; set; }
        public string? Usuario { get; set; }
        public DateTime Fecha { get; set; }
        public decimal? ExistenciaResultante { get; set; }
        public bool? BajoMinimo { get; set; }
    }
}