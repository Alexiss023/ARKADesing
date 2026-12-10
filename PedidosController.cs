using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ARKADesingAPI.Models;
using ARKADesingAPI.DTOs;

namespace ARKADesingAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PedidosController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        private static readonly string[] EstadosValidos =
        {
            "recibido",
            "en diseno",
            "en produccion",
            "listo",
            "entregado",
            "cancelado"
        };

        public PedidosController(ArkaDbContext context)
        {
            _context = context;
        }

        // GET: api/Pedidos
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Pedido>>> GetPedidos()
        {
            return await _context.Pedidos.ToListAsync();
        }

        // GET: api/Pedidos/5
        [HttpGet("{id}")]
        public async Task<ActionResult<Pedido>> GetPedido(int id)
        {
            var pedido = await _context.Pedidos.FindAsync(id);

            if (pedido == null)
            {
                return NotFound(new { mensaje = $"No se encontró el pedido con ID {id}." });
            }

            return pedido;
        }

        // POST: api/Pedidos
        [HttpPost]
        public async Task<ActionResult<Pedido>> PostPedido(Pedido pedido)
        {
            // Ignoramos validación de objetos de navegación para que solo pida los IDs
            ModelState.Remove(nameof(Pedido.IdClienteNavigation));
            ModelState.Remove(nameof(Pedido.IdUsuarioNavigation));
            ModelState.Remove(nameof(Pedido.IdCotizacionNavigation));

            // Normalizamos el estado o asignamos "recibido" como estado inicial por defecto
            if (string.IsNullOrWhiteSpace(pedido.Estado) || pedido.Estado == "string")
            {
                pedido.Estado = "recibido";
            }
            else
            {
                pedido.Estado = pedido.Estado.Trim().ToLower();
            }

            if (!EstadosValidos.Contains(pedido.Estado))
            {
                return BadRequest(new
                {
                    mensaje = $"El estado '{pedido.Estado}' no es válido.",
                    estadosPermitidos = EstadosValidos
                });
            }

            // Si no se envía fecha, asignamos la fecha actual
            if (pedido.Fecha == default)
            {
                pedido.Fecha = DateOnly.FromDateTime(DateTime.Now);
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            try
            {
                _context.Pedidos.Add(pedido);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetPedido), new { id = pedido.IdPedido }, pedido);
            }
            catch (DbUpdateException ex)
            {
                return StatusCode(500, new
                {
                    mensaje = "Error al guardar el pedido en la base de datos.",
                    detalle = ex.InnerException?.Message ?? ex.Message
                });
            }
        }

        // PUT: api/Pedidos/5
        [HttpPut("{id}")]
        public async Task<IActionResult> PutPedido(int id, Pedido pedido)
        {
            if (id != pedido.IdPedido)
            {
                return BadRequest(new { mensaje = "El ID de la URL no coincide con el ID del pedido." });
            }

            ModelState.Remove(nameof(Pedido.IdClienteNavigation));
            ModelState.Remove(nameof(Pedido.IdUsuarioNavigation));
            ModelState.Remove(nameof(Pedido.IdCotizacionNavigation));

            if (!string.IsNullOrWhiteSpace(pedido.Estado))
            {
                pedido.Estado = pedido.Estado.Trim().ToLower();
            }

            if (!EstadosValidos.Contains(pedido.Estado))
            {
                return BadRequest(new
                {
                    mensaje = $"El estado '{pedido.Estado}' no es válido.",
                    estadosPermitidos = EstadosValidos
                });
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            _context.Entry(pedido).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!PedidoExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            catch (DbUpdateException ex)
            {
                return StatusCode(500, new
                {
                    mensaje = "Error al actualizar el pedido en la base de datos.",
                    detalle = ex.InnerException?.Message ?? ex.Message
                });
            }

            return NoContent();
        }

        // PATCH: api/Pedidos/5/estado (KAN-93: Cambiar estado del pedido)
        [HttpPatch("{id}/estado")]
        public async Task<IActionResult> CambiarEstadoPedido(int id, [FromBody] CambiarEstadoPedidoDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Estado))
            {
                return BadRequest(new { mensaje = "Debe indicar el nuevo estado del pedido." });
            }

            string estadoNormalizado = dto.Estado.Trim().ToLower();

            if (!EstadosValidos.Contains(estadoNormalizado))
            {
                return BadRequest(new
                {
                    mensaje = $"El estado '{dto.Estado}' no es válido.",
                    estadosPermitidos = EstadosValidos
                });
            }

            var pedido = await _context.Pedidos.FindAsync(id);
            if (pedido == null)
            {
                return NotFound(new { mensaje = $"No se encontró el pedido con ID {id}." });
            }

            string estadoActual = pedido.Estado.Trim().ToLower();

            // Evitar modificar pedidos que ya finalizaron o fueron cancelados
            if (estadoActual == "entregado" || estadoActual == "cancelado")
            {
                return BadRequest(new
                {
                    mensaje = $"No se puede cambiar el estado de un pedido que ya está '{estadoActual}'."
                });
            }

            // Exigir saldo en 0 antes de marcar como entregado
            if (estadoNormalizado == "entregado" && pedido.Saldo > 0)
            {
                return BadRequest(new
                {
                    mensaje = $"El pedido aún tiene un saldo pendiente de L. {pedido.Saldo:N2}. Registre el pago total antes de entregarlo."
                });
            }

            pedido.Estado = estadoNormalizado;

            try
            {
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    mensaje = $"Estado del pedido #{pedido.IdPedido} actualizado a '{estadoNormalizado}'.",
                    idPedido = pedido.IdPedido,
                    estado = pedido.Estado,
                    saldo = pedido.Saldo
                });
            }
            catch (DbUpdateException ex)
            {
                return StatusCode(500, new
                {
                    mensaje = "Error al actualizar el estado del pedido.",
                    detalle = ex.InnerException?.Message ?? ex.Message
                });
            }
        }

        // DELETE: api/Pedidos/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeletePedido(int id)
        {
            var pedido = await _context.Pedidos.FindAsync(id);
            if (pedido == null)
            {
                return NotFound();
            }

            _context.Pedidos.Remove(pedido);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool PedidoExists(int id)
        {
            return _context.Pedidos.Any(e => e.IdPedido == id);
        }
    }
}
