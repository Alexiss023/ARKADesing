using ARKADesingAPI.DTOs;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class PedidosController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        private static readonly string[] EstadosPedidoValidos =
        {
            "Pendiente", "En Proceso", "Listo para Entrega", "Entregado", "Cancelado"
        };

        private static readonly string[] EstadosEntregaValidos =
        {
            "Pendiente", "Programada", "En Camino", "Entregado", "Cancelada"
        };

        public PedidosController(ArkaDbContext context)
        {
            _context = context;
        }

        // =========================================================================
        // 1. CONSULTA GENERAL E HISTORIAL FILTRADO DE PEDIDOS
        // =========================================================================

        // GET: api/Pedidos (Lista todos los pedidos con filtros opcionales para historial)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<object>>> GetPedidos(
            [FromQuery] int? idCliente = null,
            [FromQuery] string? estado = null,
            [FromQuery] DateOnly? fechaInicio = null,
            [FromQuery] DateOnly? fechaFin = null)
        {
            var query = _context.Pedidos
                .Include(p => p.IdClienteNavigation)
                .Include(p => p.DetallePedidos)
                    .ThenInclude(d => d.IdProductoNavigation)
                .Include(p => p.Entrega)
                .AsQueryable();

            if (idCliente.HasValue)
            {
                query = query.Where(p => p.IdCliente == idCliente.Value);
            }

            if (!string.IsNullOrWhiteSpace(estado))
            {
                query = query.Where(p => p.Estado.ToLower() == estado.Trim().ToLower());
            }

            if (fechaInicio.HasValue)
            {
                query = query.Where(p => p.Fecha >= fechaInicio.Value);
            }

            if (fechaFin.HasValue)
            {
                query = query.Where(p => p.Fecha <= fechaFin.Value);
            }

            var pedidos = await query
                .OrderByDescending(p => p.Fecha)
                .ThenByDescending(p => p.IdPedido)
                .Select(p => new
                {
                    p.IdPedido,
                    p.IdCliente,
                    Cliente = p.IdClienteNavigation.Nombre,
                    p.IdUsuario,
                    p.IdCotizacion,
                    p.Fecha,
                    p.FechaEntregaEstimada,
                    p.Estado,
                    p.Total,
                    p.Saldo,
                    TotalPagado = p.Total - p.Saldo,
                    Entrega = p.Entrega == null ? null : new
                    {
                        p.Entrega.IdEntrega,
                        p.Entrega.Tipo,
                        p.Entrega.Direccion,
                        p.Entrega.Fecha,
                        p.Entrega.Estado
                    },
                    Detalles = p.DetallePedidos.Select(d => new
                    {
                        d.IdDetalle,
                        d.IdProducto,
                        Producto = d.IdProductoNavigation.Nombre,
                        d.Cantidad,
                        d.PrecioUnitario,
                        d.Subtotal,
                        d.NotaPersonalizacion
                    })
                })
                .ToListAsync();

            return Ok(pedidos);
        }

        // GET: api/Pedidos/5 (Consulta un pedido completo con detalles, pagos, entrega e historial)
        [HttpGet("{id}")]
        public async Task<ActionResult<object>> GetPedido(int id)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.IdClienteNavigation)
                .Include(p => p.DetallePedidos)
                    .ThenInclude(d => d.IdProductoNavigation)
                .Include(p => p.Pagos)
                .Include(p => p.Entrega)
                .Include(p => p.HistorialEstadoPedidos)
                    .ThenInclude(h => h.IdUsuarioNavigation)
                .Where(p => p.IdPedido == id)
                .Select(p => new
                {
                    p.IdPedido,
                    p.IdCliente,
                    Cliente = p.IdClienteNavigation.Nombre,
                    p.IdUsuario,
                    p.IdCotizacion,
                    p.Fecha,
                    p.FechaEntregaEstimada,
                    p.Estado,
                    p.Total,
                    p.Saldo,
                    TotalPagado = p.Total - p.Saldo,
                    Detalles = p.DetallePedidos.Select(d => new
                    {
                        d.IdDetalle,
                        d.IdProducto,
                        Producto = d.IdProductoNavigation.Nombre,
                        d.Cantidad,
                        d.PrecioUnitario,
                        d.Subtotal,
                        d.NotaPersonalizacion
                    }),
                    Pagos = p.Pagos.OrderByDescending(pg => pg.Fecha).Select(pg => new
                    {
                        pg.IdPago,
                        pg.Fecha,
                        pg.Monto,
                        pg.Metodo,
                        pg.Referencia
                    }),
                    Entrega = p.Entrega == null ? null : new
                    {
                        p.Entrega.IdEntrega,
                        p.Entrega.Tipo,
                        p.Entrega.Direccion,
                        p.Entrega.Fecha,
                        p.Entrega.Estado
                    },
                    Historial = p.HistorialEstadoPedidos.OrderByDescending(h => h.Fecha).Select(h => new
                    {
                        h.IdHistorial,
                        h.Estado,
                        h.Fecha,
                        Usuario = h.IdUsuarioNavigation.Nombre,
                        h.Observacion
                    })
                })
                .FirstOrDefaultAsync();

            if (pedido == null)
            {
                return NotFound(new { mensaje = "Pedido no encontrado." });
            }

            return Ok(pedido);
        }

        // =========================================================================
        // 2. CREAR PEDIDO CON DETALLES Y CÁLCULO DE TOTAL / SALDO
        // =========================================================================

        // POST: api/Pedidos (Crea pedido directo con sus productos y calcula Total y Saldo)
        [HttpPost]
        public async Task<ActionResult> PostPedido(PedidoCreateDTO dto)
        {
            if (dto.Detalles == null || !dto.Detalles.Any())
            {
                return BadRequest(new { mensaje = "El pedido debe incluir al menos un producto en el detalle." });
            }

            if (!await _context.Clientes.AnyAsync(c => c.IdCliente == dto.IdCliente))
            {
                return BadRequest(new { mensaje = "El cliente especificado no existe." });
            }

            if (!await _context.Usuarios.AnyAsync(u => u.IdUsuario == dto.IdUsuario))
            {
                return BadRequest(new { mensaje = "El usuario especificado no existe." });
            }

            var nuevoPedido = new Pedido
            {
                IdCliente = dto.IdCliente,
                IdUsuario = dto.IdUsuario,
                IdCotizacion = dto.IdCotizacion,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                FechaEntregaEstimada = dto.FechaEntregaEstimada,
                Estado = "Pendiente",
                Total = 0,
                Saldo = 0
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

                nuevoPedido.DetallePedidos.Add(new DetallePedido
                {
                    IdProducto = item.IdProducto,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = precioUnitario,
                    Subtotal = subtotal,
                    NotaPersonalizacion = item.NotaPersonalizacion
                });
            }

            nuevoPedido.Total = totalGeneral;
            nuevoPedido.Saldo = totalGeneral;

            // Registro automático en el historial de estados
            nuevoPedido.HistorialEstadoPedidos.Add(new HistorialEstadoPedido
            {
                IdUsuario = dto.IdUsuario,
                Estado = "Pendiente",
                Fecha = DateTime.Now,
                Observacion = string.IsNullOrWhiteSpace(dto.ObservacionInicial) ? "Pedido creado." : dto.ObservacionInicial
            });

            _context.Pedidos.Add(nuevoPedido);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetPedido), new { id = nuevoPedido.IdPedido }, new
            {
                mensaje = "Pedido creado exitosamente.",
                idPedido = nuevoPedido.IdPedido,
                total = nuevoPedido.Total,
                saldo = nuevoPedido.Saldo,
                estado = nuevoPedido.Estado
            });
        }

        // POST: api/Pedidos/desde-cotizacion/5 (Convierte una cotización aprobada en pedido)
        [HttpPost("desde-cotizacion/{idCotizacion}")]
        public async Task<ActionResult> CrearPedidoDesdeCotizacion(int idCotizacion, PedidoDesdeCotizacionDTO dto)
        {
            var cotizacion = await _context.Cotizacions
                .Include(c => c.DetalleCotizacions)
                .Include(c => c.Pedido)
                .FirstOrDefaultAsync(c => c.IdCotizacion == idCotizacion);

            if (cotizacion == null)
            {
                return NotFound(new { mensaje = "Cotización no encontrada." });
            }

            if (cotizacion.Pedido != null || cotizacion.Estado == "Convertida")
            {
                return BadRequest(new { mensaje = "Esta cotización ya fue convertida en un pedido." });
            }

            if (cotizacion.Estado != "Aprobada")
            {
                return BadRequest(new { mensaje = $"Solo se pueden convertir cotizaciones en estado 'Aprobada'. Estado actual: '{cotizacion.Estado}'." });
            }

            if (!await _context.Usuarios.AnyAsync(u => u.IdUsuario == dto.IdUsuario))
            {
                return BadRequest(new { mensaje = "El usuario especificado no existe." });
            }

            var nuevoPedido = new Pedido
            {
                IdCliente = cotizacion.IdCliente,
                IdUsuario = dto.IdUsuario,
                IdCotizacion = cotizacion.IdCotizacion,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                FechaEntregaEstimada = dto.FechaEntregaEstimada,
                Estado = "Pendiente",
                Total = cotizacion.Total,
                Saldo = cotizacion.Total
            };

            foreach (var det in cotizacion.DetalleCotizacions)
            {
                nuevoPedido.DetallePedidos.Add(new DetallePedido
                {
                    IdProducto = det.IdProducto,
                    Cantidad = det.Cantidad,
                    PrecioUnitario = det.PrecioUnitario,
                    Subtotal = det.Subtotal,
                    NotaPersonalizacion = det.NotaPersonalizacion
                });
            }

            nuevoPedido.HistorialEstadoPedidos.Add(new HistorialEstadoPedido
            {
                IdUsuario = dto.IdUsuario,
                Estado = "Pendiente",
                Fecha = DateTime.Now,
                Observacion = string.IsNullOrWhiteSpace(dto.Observacion)
                    ? $"Pedido generado desde la cotización #{cotizacion.IdCotizacion}."
                    : dto.Observacion
            });

            cotizacion.Estado = "Convertida";

            _context.Pedidos.Add(nuevoPedido);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetPedido), new { id = nuevoPedido.IdPedido }, new
            {
                mensaje = "Cotización convertida en pedido exitosamente.",
                idPedido = nuevoPedido.IdPedido,
                idCotizacion = cotizacion.IdCotizacion,
                total = nuevoPedido.Total,
                saldo = nuevoPedido.Saldo
            });
        }

        // =========================================================================
        // 3. PAGOS Y CONTROL DE SALDO
        // =========================================================================

        // GET: api/Pedidos/5/pagos (Consulta los pagos y el resumen de saldo de un pedido)
        [HttpGet("{id}/pagos")]
        public async Task<ActionResult<object>> GetPagosPorPedido(int id)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Pagos)
                .FirstOrDefaultAsync(p => p.IdPedido == id);

            if (pedido == null)
            {
                return NotFound(new { mensaje = "Pedido no encontrado." });
            }

            return Ok(new
            {
                idPedido = pedido.IdPedido,
                totalPedido = pedido.Total,
                totalPagado = pedido.Total - pedido.Saldo,
                saldoPendiente = pedido.Saldo,
                pagadoCompleto = pedido.Saldo == 0,
                pagos = pedido.Pagos.OrderByDescending(pg => pg.Fecha).Select(pg => new
                {
                    pg.IdPago,
                    pg.Fecha,
                    pg.Monto,
                    pg.Metodo,
                    pg.Referencia
                })
            });
        }

        // POST: api/Pedidos/5/pagos (Registra un pago/abono y descuenta automáticamente del saldo)
        [HttpPost("{id}/pagos")]
        public async Task<ActionResult> RegistrarPago(int id, PagoCreateDTO dto)
        {
            var pedido = await _context.Pedidos.FindAsync(id);
            if (pedido == null)
            {
                return NotFound(new { mensaje = "Pedido no encontrado." });
            }

            if (pedido.Estado == "Cancelado")
            {
                return BadRequest(new { mensaje = "No se pueden registrar pagos en un pedido cancelado." });
            }

            if (dto.Monto <= 0)
            {
                return BadRequest(new { mensaje = "El monto del pago debe ser mayor a 0." });
            }

            if (pedido.Saldo <= 0)
            {
                return BadRequest(new { mensaje = "Este pedido ya se encuentra pagado en su totalidad (Saldo = 0)." });
            }

            if (dto.Monto > pedido.Saldo)
            {
                return BadRequest(new
                {
                    mensaje = $"El monto del pago ({dto.Monto}) excede el saldo pendiente ({pedido.Saldo})."
                });
            }

            var nuevoPago = new Pago
            {
                IdPedido = id,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                Monto = dto.Monto,
                Metodo = string.IsNullOrWhiteSpace(dto.Metodo) ? "Efectivo" : dto.Metodo.Trim(),
                Referencia = dto.Referencia
            };

            pedido.Saldo -= dto.Monto;

            _context.Pagos.Add(nuevoPago);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = pedido.Saldo == 0 ? "Pago registrado. El pedido ha sido liquidado por completo." : "Abono registrado exitosamente.",
                idPago = nuevoPago.IdPago,
                idPedido = pedido.IdPedido,
                montoAbonado = nuevoPago.Monto,
                totalPedido = pedido.Total,
                saldoRestante = pedido.Saldo
            });
        }

        // =========================================================================
        // 4. GESTIÓN DE ENTREGAS
        // =========================================================================

        // GET: api/Pedidos/5/entrega (Consulta los datos de entrega de un pedido)
        [HttpGet("{id}/entrega")]
        public async Task<ActionResult<object>> GetEntregaPedido(int id)
        {
            var entrega = await _context.Entregas
                .Where(e => e.IdPedido == id)
                .Select(e => new
                {
                    e.IdEntrega,
                    e.IdPedido,
                    e.Tipo,
                    e.Direccion,
                    e.Fecha,
                    e.Estado
                })
                .FirstOrDefaultAsync();

            if (entrega == null)
            {
                return NotFound(new { mensaje = "Este pedido aún no tiene una entrega programada." });
            }

            return Ok(entrega);
        }

        // PUT: api/Pedidos/5/entrega (Programa o actualiza la entrega de un pedido)
        [HttpPut("{id}/entrega")]
        public async Task<ActionResult> ConfigurarOActualizarEntrega(int id, EntregaUpsertDTO dto)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.Entrega)
                .FirstOrDefaultAsync(p => p.IdPedido == id);

            if (pedido == null)
            {
                return NotFound(new { mensaje = "Pedido no encontrado." });
            }

            if (pedido.Estado == "Cancelado")
            {
                return BadRequest(new { mensaje = "No se puede gestionar entrega para un pedido cancelado." });
            }

            if (!await _context.Usuarios.AnyAsync(u => u.IdUsuario == dto.IdUsuario))
            {
                return BadRequest(new { mensaje = "El usuario especificado no existe." });
            }

            var estadoEntregaNormalizado = EstadosEntregaValidos
                .FirstOrDefault(e => e.Equals(dto.Estado?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (estadoEntregaNormalizado == null)
            {
                return BadRequest(new
                {
                    mensaje = $"Estado de entrega no válido. Permitidos: {string.Join(", ", EstadosEntregaValidos)}."
                });
            }

            if (pedido.Entrega == null)
            {
                pedido.Entrega = new Entrega
                {
                    IdPedido = id,
                    Tipo = string.IsNullOrWhiteSpace(dto.Tipo) ? "Local" : dto.Tipo.Trim(),
                    Direccion = dto.Direccion,
                    Fecha = dto.Fecha,
                    Estado = estadoEntregaNormalizado
                };
                _context.Entregas.Add(pedido.Entrega);
            }
            else
            {
                pedido.Entrega.Tipo = string.IsNullOrWhiteSpace(dto.Tipo) ? pedido.Entrega.Tipo : dto.Tipo.Trim();
                pedido.Entrega.Direccion = dto.Direccion;
                pedido.Entrega.Fecha = dto.Fecha;
                pedido.Entrega.Estado = estadoEntregaNormalizado;
            }

            // Si la entrega se marca como Entregado, sincronizar el pedido y registrar en historial
            if (estadoEntregaNormalizado == "Entregado" && pedido.Estado != "Entregado")
            {
                pedido.Estado = "Entregado";
                _context.HistorialEstadoPedidos.Add(new HistorialEstadoPedido
                {
                    IdPedido = id,
                    IdUsuario = dto.IdUsuario,
                    Estado = "Entregado",
                    Fecha = DateTime.Now,
                    Observacion = $"Entrega completada ({pedido.Entrega.Tipo})."
                });
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = "Información de entrega guardada correctamente.",
                idEntrega = pedido.Entrega.IdEntrega,
                idPedido = pedido.IdPedido,
                tipo = pedido.Entrega.Tipo,
                direccion = pedido.Entrega.Direccion,
                fecha = pedido.Entrega.Fecha,
                estadoEntrega = pedido.Entrega.Estado,
                estadoPedido = pedido.Estado
            });
        }

        // =========================================================================
        // 5. HISTORIAL Y CAMBIO DE ESTADOS DE PEDIDO
        // =========================================================================

        // PATCH: api/Pedidos/5/estado (Cambia el estado del pedido y guarda trazabilidad en HistorialEstadoPedido)
        [HttpPatch("{id}/estado")]
        public async Task<ActionResult> CambiarEstadoPedido(int id, CambioEstadoPedidoDTO dto)
        {
            var estadoNormalizado = EstadosPedidoValidos
                .FirstOrDefault(e => e.Equals(dto.NuevoEstado?.Trim(), StringComparison.OrdinalIgnoreCase));

            if (estadoNormalizado == null)
            {
                return BadRequest(new
                {
                    mensaje = $"Estado no válido. Estados permitidos: {string.Join(", ", EstadosPedidoValidos)}."
                });
            }

            var pedido = await _context.Pedidos.FindAsync(id);
            if (pedido == null)
            {
                return NotFound(new { mensaje = "Pedido no encontrado." });
            }

            if (!await _context.Usuarios.AnyAsync(u => u.IdUsuario == dto.IdUsuario))
            {
                return BadRequest(new { mensaje = "El usuario especificado no existe." });
            }

            if (pedido.Estado == "Entregado" && estadoNormalizado != "Entregado")
            {
                return BadRequest(new { mensaje = "Un pedido ya entregado no puede retroceder de estado." });
            }

            pedido.Estado = estadoNormalizado;

            _context.HistorialEstadoPedidos.Add(new HistorialEstadoPedido
            {
                IdPedido = id,
                IdUsuario = dto.IdUsuario,
                Estado = estadoNormalizado,
                Fecha = DateTime.Now,
                Observacion = string.IsNullOrWhiteSpace(dto.Observacion)
                    ? $"Estado actualizado a {estadoNormalizado}."
                    : dto.Observacion
            });

            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = $"Estado del pedido actualizado a '{estadoNormalizado}'.",
                idPedido = pedido.IdPedido,
                estado = pedido.Estado
            });
        }

        // GET: api/Pedidos/5/historial (Consulta la línea de tiempo de cambios de estado de un pedido)
        [HttpGet("{id}/historial")]
        public async Task<ActionResult<IEnumerable<object>>> GetHistorialPedido(int id)
        {
            if (!await _context.Pedidos.AnyAsync(p => p.IdPedido == id))
            {
                return NotFound(new { mensaje = "Pedido no encontrado." });
            }

            var historial = await _context.HistorialEstadoPedidos
                .Include(h => h.IdUsuarioNavigation)
                .Where(h => h.IdPedido == id)
                .OrderByDescending(h => h.Fecha)
                .Select(h => new
                {
                    h.IdHistorial,
                    h.IdPedido,
                    h.Estado,
                    h.Fecha,
                    h.IdUsuario,
                    Usuario = h.IdUsuarioNavigation.Nombre,
                    h.Observacion
                })
                .ToListAsync();

            return Ok(historial);
        }

        // DELETE: api/Pedidos/5 (Elimina un pedido solo si está Pendiente y sin pagos)
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeletePedido(int id)
        {
            var pedido = await _context.Pedidos
                .Include(p => p.DetallePedidos)
                .Include(p => p.Pagos)
                .Include(p => p.Entrega)
                .Include(p => p.HistorialEstadoPedidos)
                .FirstOrDefaultAsync(p => p.IdPedido == id);

            if (pedido == null)
            {
                return NotFound(new { mensaje = "Pedido no encontrado." });
            }

            if (pedido.Pagos.Any())
            {
                return BadRequest(new { mensaje = "No se puede eliminar un pedido que ya tiene pagos registrados." });
            }

            if (pedido.Entrega != null)
            {
                _context.Entregas.Remove(pedido.Entrega);
            }

            _context.HistorialEstadoPedidos.RemoveRange(pedido.HistorialEstadoPedidos);
            _context.DetallePedidos.RemoveRange(pedido.DetallePedidos);
            _context.Pedidos.Remove(pedido);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}