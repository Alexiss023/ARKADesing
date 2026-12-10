using ARKADesingAPI.DTOs;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CotizacionesController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        // Estados permitidos para el flujo de cotizaciones
        private static readonly string[] EstadosValidos = { "Pendiente", "Aprobada", "Rechazada", "Vencida", "Convertida" };

        public CotizacionesController(ArkaDbContext context)
        {
            _context = context;
        }

        // 1. GET: api/Cotizaciones (Lista todas las cotizaciones con cliente y productos)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<object>>> GetCotizaciones()
        {
            var cotizaciones = await _context.Cotizacions
                .Include(c => c.IdClienteNavigation)
                .Include(c => c.DetalleCotizacions)
                    .ThenInclude(d => d.IdProductoNavigation)
                .Select(c => new
                {
                    c.IdCotizacion,
                    c.IdCliente,
                    Cliente = c.IdClienteNavigation.Nombre,
                    c.IdUsuario,
                    c.Fecha,
                    c.Vigencia,
                    c.DescripcionTrabajo,
                    c.Estado,
                    c.Total,
                    Detalles = c.DetalleCotizacions.Select(d => new
                    {
                        d.IdDetalleCotizacion,
                        d.IdProducto,
                        Producto = d.IdProductoNavigation.Nombre,
                        d.Cantidad,
                        d.PrecioUnitario,
                        d.Subtotal,
                        d.NotaPersonalizacion
                    })
                })
                .ToListAsync();

            return Ok(cotizaciones);
        }

        // 2. GET: api/Cotizaciones/5 (Consulta una cotización por ID con sus detalles)
        [HttpGet("{id}")]
        public async Task<ActionResult<object>> GetCotizacion(int id)
        {
            var cotizacion = await _context.Cotizacions
                .Include(c => c.IdClienteNavigation)
                .Include(c => c.DetalleCotizacions)
                    .ThenInclude(d => d.IdProductoNavigation)
                .Where(c => c.IdCotizacion == id)
                .Select(c => new
                {
                    c.IdCotizacion,
                    c.IdCliente,
                    Cliente = c.IdClienteNavigation.Nombre,
                    c.IdUsuario,
                    c.Fecha,
                    c.Vigencia,
                    c.DescripcionTrabajo,
                    c.Estado,
                    c.Total,
                    Detalles = c.DetalleCotizacions.Select(d => new
                    {
                        d.IdDetalleCotizacion,
                        d.IdProducto,
                        Producto = d.IdProductoNavigation.Nombre,
                        d.Cantidad,
                        d.PrecioUnitario,
                        d.Subtotal,
                        d.NotaPersonalizacion
                    })
                })
                .FirstOrDefaultAsync();

            if (cotizacion == null)
            {
                return NotFound(new { mensaje = "Cotización no encontrada." });
            }

            return Ok(cotizacion);
        }

        // 3. GET: api/Cotizaciones/estado/Pendiente (Filtra cotizaciones por estado)
        [HttpGet("estado/{estado}")]
        public async Task<ActionResult<IEnumerable<object>>> GetCotizacionesPorEstado(string estado)
        {
            var cotizaciones = await _context.Cotizacions
                .Include(c => c.IdClienteNavigation)
                .Where(c => c.Estado.ToLower() == estado.Trim().ToLower())
                .Select(c => new
                {
                    c.IdCotizacion,
                    c.IdCliente,
                    Cliente = c.IdClienteNavigation.Nombre,
                    c.Fecha,
                    c.Vigencia,
                    c.Total,
                    c.Estado
                })
                .ToListAsync();

            return Ok(cotizaciones);
        }

        // 4. POST: api/Cotizaciones/calcular (Previsualiza subtotales y total sin guardar)
        [HttpPost("calcular")]
        public async Task<ActionResult<object>> CalcularCotizacion([FromBody] List<DetalleCotizacionCreateDTO> detalles)
        {
            if (detalles == null || !detalles.Any())
            {
                return BadRequest(new { mensaje = "Debe enviar al menos un producto para calcular." });
            }

            decimal totalGeneral = 0;
            var detallesCalculados = new List<object>();

            foreach (var item in detalles)
            {
                if (item.Cantidad <= 0)
                {
                    return BadRequest(new { mensaje = $"La cantidad para el producto ID {item.IdProducto} debe ser mayor a 0." });
                }

                var producto = await _context.Productos.FindAsync(item.IdProducto);
                if (producto == null)
                {
                    return BadRequest(new { mensaje = $"El producto con ID {item.IdProducto} no existe." });
                }

                decimal precioUnitario = producto.PrecioBase;
                decimal subtotal = precioUnitario * item.Cantidad;
                totalGeneral += subtotal;

                detallesCalculados.Add(new
                {
                    item.IdProducto,
                    Producto = producto.Nombre,
                    item.Cantidad,
                    PrecioUnitario = precioUnitario,
                    Subtotal = subtotal,
                    item.NotaPersonalizacion
                });
            }

            return Ok(new
            {
                detalles = detallesCalculados,
                total = totalGeneral
            });
        }

        // 5. POST: api/Cotizaciones (Crea la cotización con sus detalles y calcula subtotales y total)
        [HttpPost]
        public async Task<ActionResult> PostCotizacion(CotizacionCreateDTO dto)
        {
            if (dto.Detalles == null || !dto.Detalles.Any())
            {
                return BadRequest(new { mensaje = "La cotización debe incluir al menos un producto." });
            }

            bool clienteExiste = await _context.Clientes.AnyAsync(c => c.IdCliente == dto.IdCliente);
            if (!clienteExiste)
            {
                return BadRequest(new { mensaje = "El cliente especificado no existe." });
            }

            bool usuarioExiste = await _context.Usuarios.AnyAsync(u => u.IdUsuario == dto.IdUsuario);
            if (!usuarioExiste)
            {
                return BadRequest(new { mensaje = "El usuario especificado no existe." });
            }

            var estadoNormalizado = EstadosValidos.FirstOrDefault(e => e.Equals(dto.Estado?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Pendiente";

            var nuevaCotizacion = new Cotizacion
            {
                IdCliente = dto.IdCliente,
                IdUsuario = dto.IdUsuario,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                Vigencia = dto.Vigencia,
                DescripcionTrabajo = dto.DescripcionTrabajo,
                Estado = estadoNormalizado,
                Total = 0
            };

            decimal totalGeneral = 0;

            foreach (var item in dto.Detalles)
            {
                if (item.Cantidad <= 0)
                {
                    return BadRequest(new { mensaje = $"La cantidad para el producto ID {item.IdProducto} debe ser mayor a 0." });
                }

                var producto = await _context.Productos.FindAsync(item.IdProducto);
                if (producto == null)
                {
                    return BadRequest(new { mensaje = $"El producto con ID {item.IdProducto} no existe." });
                }

                decimal precioUnitario = producto.PrecioBase;
                decimal subtotal = precioUnitario * item.Cantidad;
                totalGeneral += subtotal;

                nuevaCotizacion.DetalleCotizacions.Add(new DetalleCotizacion
                {
                    IdProducto = item.IdProducto,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = precioUnitario,
                    Subtotal = subtotal,
                    NotaPersonalizacion = item.NotaPersonalizacion
                });
            }

            nuevaCotizacion.Total = totalGeneral;

            _context.Cotizacions.Add(nuevaCotizacion);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetCotizacion), new { id = nuevaCotizacion.IdCotizacion }, new
            {
                mensaje = "Cotización creada exitosamente.",
                idCotizacion = nuevaCotizacion.IdCotizacion,
                estado = nuevaCotizacion.Estado,
                totalCalculado = nuevaCotizacion.Total
            });
        }

        // 6. PUT: api/Cotizaciones/5 (Edita productos/datos de la cotización y recalcula total)
        [HttpPut("{id}")]
        public async Task<IActionResult> PutCotizacion(int id, CotizacionCreateDTO dto)
        {
            var cotizacionExistente = await _context.Cotizacions
                .Include(c => c.DetalleCotizacions)
                .FirstOrDefaultAsync(c => c.IdCotizacion == id);

            if (cotizacionExistente == null)
            {
                return NotFound(new { mensaje = "Cotización no encontrada." });
            }

            if (cotizacionExistente.Estado == "Convertida")
            {
                return BadRequest(new { mensaje = "No se puede editar una cotización que ya fue convertida en pedido." });
            }

            if (dto.Detalles == null || !dto.Detalles.Any())
            {
                return BadRequest(new { mensaje = "La cotización debe incluir al menos un producto." });
            }

            cotizacionExistente.IdCliente = dto.IdCliente;
            cotizacionExistente.IdUsuario = dto.IdUsuario;
            cotizacionExistente.Vigencia = dto.Vigencia;
            cotizacionExistente.DescripcionTrabajo = dto.DescripcionTrabajo;

            var estadoNormalizado = EstadosValidos.FirstOrDefault(e => e.Equals(dto.Estado?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (estadoNormalizado != null)
            {
                cotizacionExistente.Estado = estadoNormalizado;
            }

            _context.DetalleCotizacions.RemoveRange(cotizacionExistente.DetalleCotizacions);

            decimal totalGeneral = 0;

            foreach (var item in dto.Detalles)
            {
                if (item.Cantidad <= 0)
                {
                    return BadRequest(new { mensaje = $"La cantidad para el producto ID {item.IdProducto} debe ser mayor a 0." });
                }

                var producto = await _context.Productos.FindAsync(item.IdProducto);
                if (producto == null)
                {
                    return BadRequest(new { mensaje = $"El producto con ID {item.IdProducto} no existe." });
                }

                decimal precioUnitario = producto.PrecioBase;
                decimal subtotal = precioUnitario * item.Cantidad;
                totalGeneral += subtotal;

                cotizacionExistente.DetalleCotizacions.Add(new DetalleCotizacion
                {
                    IdProducto = item.IdProducto,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = precioUnitario,
                    Subtotal = subtotal,
                    NotaPersonalizacion = item.NotaPersonalizacion
                });
            }

            cotizacionExistente.Total = totalGeneral;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = "Cotización actualizada y total recalculado.",
                idCotizacion = cotizacionExistente.IdCotizacion,
                totalCalculado = cotizacionExistente.Total
            });
        }

        // 7. PATCH: api/Cotizaciones/5/estado (Cambia el estado de la cotización con validaciones)
        [HttpPatch("{id}/estado")]
        public async Task<IActionResult> CambiarEstadoCotizacion(int id, [FromBody] string nuevoEstado)
        {
            if (string.IsNullOrWhiteSpace(nuevoEstado))
            {
                return BadRequest(new { mensaje = "Debe indicar el nuevo estado." });
            }

            var estadoNormalizado = EstadosValidos.FirstOrDefault(e => e.Equals(nuevoEstado.Trim(), StringComparison.OrdinalIgnoreCase));
            if (estadoNormalizado == null)
            {
                return BadRequest(new
                {
                    mensaje = $"Estado '{nuevoEstado}' no válido. Estados permitidos: {string.Join(", ", EstadosValidos)}."
                });
            }

            var cotizacion = await _context.Cotizacions.FindAsync(id);
            if (cotizacion == null)
            {
                return NotFound(new { mensaje = "Cotización no encontrada." });
            }

            if (estadoNormalizado == "Aprobada" && cotizacion.Vigencia < DateOnly.FromDateTime(DateTime.Now))
            {
                cotizacion.Estado = "Vencida";
                await _context.SaveChangesAsync();
                return BadRequest(new { mensaje = "La fecha de vigencia expiró; no se puede aprobar. Estado actualizado a Vencida." });
            }

            if (cotizacion.Estado == "Convertida" && estadoNormalizado != "Convertida")
            {
                return BadRequest(new { mensaje = "No se puede cambiar el estado de una cotización que ya fue convertida en pedido." });
            }

            cotizacion.Estado = estadoNormalizado;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = $"Estado actualizado a '{estadoNormalizado}'.",
                idCotizacion = cotizacion.IdCotizacion,
                estado = cotizacion.Estado
            });
        }

        // 8. DELETE: api/Cotizaciones/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCotizacion(int id)
        {
            var cotizacion = await _context.Cotizacions
                .Include(c => c.DetalleCotizacions)
                .Include(c => c.Pedido)
                .FirstOrDefaultAsync(c => c.IdCotizacion == id);

            if (cotizacion == null)
            {
                return NotFound(new { mensaje = "Cotización no encontrada." });
            }

            if (cotizacion.Pedido != null)
            {
                return BadRequest(new { mensaje = "No se puede eliminar la cotización porque ya tiene un pedido asociado." });
            }

            _context.DetalleCotizacions.RemoveRange(cotizacion.DetalleCotizacions);
            _context.Cotizacions.Remove(cotizacion);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // 9. POST: api/Cotizaciones/5/convertir-a-pedido (Flujo KAN-91)
        [HttpPost("{id}/convertir-a-pedido")]
        public async Task<IActionResult> ConvertirAPedido(int id, [FromBody] DateOnly? fechaEntregaEstimada = null)
        {
            var cotizacion = await _context.Cotizacions
                .Include(c => c.DetalleCotizacions)
                .Include(c => c.Pedido)
                .FirstOrDefaultAsync(c => c.IdCotizacion == id);

            if (cotizacion == null)
            {
                return NotFound(new { mensaje = "Cotización no encontrada." });
            }

            // Validar que esté en estado "Aprobada"
            if (!string.Equals(cotizacion.Estado, "Aprobada", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { mensaje = $"Solo se pueden convertir cotizaciones aprobadas. Estado actual: '{cotizacion.Estado}'." });
            }

            // Validar que no haya sido convertida antes
            if (cotizacion.Pedido != null || cotizacion.Estado == "Convertida")
            {
                return BadRequest(new { mensaje = "Esta cotización ya fue convertida a pedido anteriormente." });
            }

            // Validar que la vigencia no haya expirado
            if (cotizacion.Vigencia < DateOnly.FromDateTime(DateTime.Now))
            {
                cotizacion.Estado = "Vencida";
                await _context.SaveChangesAsync();
                return BadRequest(new { mensaje = "La cotización está vencida y no puede convertirse en pedido." });
            }

            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                // 1. Crear el Pedido
                var nuevoPedido = new Pedido
                {
                    IdCliente = cotizacion.IdCliente,
                    IdUsuario = cotizacion.IdUsuario,
                    IdCotizacion = cotizacion.IdCotizacion,
                    Fecha = DateOnly.FromDateTime(DateTime.Now),
                    FechaEntregaEstimada = fechaEntregaEstimada ?? DateOnly.FromDateTime(DateTime.Now.AddDays(7)),
                    Estado = "recibido",
                    Total = cotizacion.Total,
                    Saldo = cotizacion.Total
                };

                _context.Pedidos.Add(nuevoPedido);
                await _context.SaveChangesAsync();

                // 2. Copiar los productos de DetalleCotizacion a DetallePedido
                foreach (var det in cotizacion.DetalleCotizacions)
                {
                    var detallePedido = new DetallePedido
                    {
                        IdPedido = nuevoPedido.IdPedido,
                        IdProducto = det.IdProducto,
                        Cantidad = det.Cantidad,
                        PrecioUnitario = det.PrecioUnitario,
                        Subtotal = det.Subtotal
                    };
                    _context.DetallePedidos.Add(detallePedido);
                }

                // 3. Cambiar el estado de la cotización a "Convertida"
                cotizacion.Estado = "Convertida";

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    mensaje = "Cotización convertida a pedido exitosamente.",
                    idPedido = nuevoPedido.IdPedido,
                    idCotizacion = cotizacion.IdCotizacion,
                    estadoCotizacion = cotizacion.Estado,
                    total = nuevoPedido.Total
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new
                {
                    mensaje = "Error al convertir la cotización en pedido.",
                    detalle = ex.InnerException?.Message ?? ex.Message
                });
            }
        }
    }
}
