using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace ARKADesingAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CotizacionesController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        public CotizacionesController(ArkaDbContext context)
        {
            _context = context;
        }

        // GET: api/Cotizaciones
        [HttpGet]
        public async Task<ActionResult<IEnumerable<object>>> GetCotizaciones()
        {
            var lista = await _context.Cotizacions
                .Include(c => c.IdClienteNavigation)
                .OrderByDescending(c => c.IdCotizacion)
                .Select(c => new
                {
                    c.IdCotizacion,
                    c.IdCliente,
                    Cliente = c.IdClienteNavigation != null ? c.IdClienteNavigation.Nombre : $"Cliente #{c.IdCliente}",
                    c.IdUsuario,
                    c.Fecha,
                    c.Vigencia,
                    c.DescripcionTrabajo,
                    c.Estado,
                    c.Total
                })
                .ToListAsync();

            return Ok(lista);
        }

        // GET: api/Cotizaciones/estado/Pendiente
        [HttpGet("estado/{estado}")]
        public async Task<ActionResult<IEnumerable<object>>> GetPorEstado(string estado)
        {
            var lista = await _context.Cotizacions
                .Include(c => c.IdClienteNavigation)
                .Where(c => c.Estado.ToLower() == estado.ToLower())
                .OrderByDescending(c => c.IdCotizacion)
                .Select(c => new
                {
                    c.IdCotizacion,
                    c.IdCliente,
                    Cliente = c.IdClienteNavigation != null ? c.IdClienteNavigation.Nombre : $"Cliente #{c.IdCliente}",
                    c.IdUsuario,
                    c.Fecha,
                    c.Vigencia,
                    c.DescripcionTrabajo,
                    c.Estado,
                    c.Total
                })
                .ToListAsync();

            return Ok(lista);
        }

        // GET: api/Cotizaciones/5 (Incluye detalles para el recibo de impresión)
        [HttpGet("{id}")]
        public async Task<ActionResult<object>> GetCotizacion(int id)
        {
            var cot = await _context.Cotizacions
                .Include(c => c.IdClienteNavigation)
                .Include(c => c.IdUsuarioNavigation)
                .Include(c => c.DetalleCotizacions)
                    .ThenInclude(d => d.IdProductoNavigation)
                .FirstOrDefaultAsync(c => c.IdCotizacion == id);

            if (cot == null)
                return NotFound(new { mensaje = "Cotización no encontrada." });

            return Ok(new
            {
                cot.IdCotizacion,
                cot.IdCliente,
                Cliente = cot.IdClienteNavigation?.Nombre ?? $"Cliente #{cot.IdCliente}",
                cot.IdUsuario,
                Usuario = cot.IdUsuarioNavigation?.Nombre ?? $"Usuario #{cot.IdUsuario}",
                cot.Fecha,
                cot.Vigencia,
                cot.DescripcionTrabajo,
                cot.Estado,
                cot.Total,
                Detalles = cot.DetalleCotizacions.Select(d => new
                {
                    d.IdDetalleCotizacion,
                    d.IdProducto,
                    Producto = d.IdProductoNavigation?.Nombre ?? $"Producto #{d.IdProducto}",
                    d.Cantidad,
                    d.PrecioUnitario,
                    d.Subtotal,
                    d.NotaPersonalizacion
                })
            });
        }

        // POST: api/Cotizaciones/calcular
        [HttpPost("calcular")]
        public async Task<IActionResult> CalcularTotal([FromBody] List<DetalleCotizacionInputDto> detalles)
        {
            if (detalles == null || !detalles.Any())
                return BadRequest(new { mensaje = "Debes agregar al menos un producto." });

            decimal total = 0;
            foreach (var item in detalles)
            {
                var prod = await _context.Productos.FindAsync(item.IdProducto);
                if (prod != null)
                {
                    total += prod.PrecioBase * item.Cantidad;
                }
            }

            return Ok(new { total });
        }

        // POST: api/Cotizaciones
        [HttpPost]
        public async Task<IActionResult> PostCotizacion([FromBody] CrearCotizacionDto dto)
        {
            if (dto.Detalles == null || !dto.Detalles.Any())
                return BadRequest(new { mensaje = "La cotización debe tener al menos un producto." });

            var cotizacion = new Cotizacion
            {
                IdCliente = dto.IdCliente,
                IdUsuario = dto.IdUsuario > 0 ? dto.IdUsuario : 1,
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                Vigencia = dto.Vigencia,
                DescripcionTrabajo = dto.DescripcionTrabajo,
                Estado = string.IsNullOrWhiteSpace(dto.Estado) ? "Pendiente" : dto.Estado
            };

            decimal total = 0;
            foreach (var item in dto.Detalles)
            {
                var producto = await _context.Productos.FindAsync(item.IdProducto);
                if (producto == null)
                    return BadRequest(new { mensaje = $"El producto #{item.IdProducto} no existe." });

                decimal subtotal = producto.PrecioBase * item.Cantidad;
                total += subtotal;

                cotizacion.DetalleCotizacions.Add(new DetalleCotizacion
                {
                    IdProducto = item.IdProducto,
                    Cantidad = item.Cantidad,
                    PrecioUnitario = producto.PrecioBase,
                    Subtotal = subtotal,
                    NotaPersonalizacion = item.NotaPersonalizacion
                });
            }

            cotizacion.Total = total;
            _context.Cotizacions.Add(cotizacion);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = "Cotización creada correctamente.",
                idCotizacion = cotizacion.IdCotizacion,
                total = cotizacion.Total
            });
        }

        // PATCH: api/Cotizaciones/5/estado
        [HttpPatch("{id}/estado")]
        public async Task<IActionResult> CambiarEstado(int id, [FromBody] string nuevoEstado)
        {
            var cot = await _context.Cotizacions.FindAsync(id);
            if (cot == null)
                return NotFound(new { mensaje = "Cotización no encontrada." });

            cot.Estado = nuevoEstado;
            await _context.SaveChangesAsync();

            return Ok(new { mensaje = "Estado actualizado correctamente." });
        }

        // POST: api/Cotizaciones/5/convertir-a-pedido
        [HttpPost("{id}/convertir-a-pedido")]
        public async Task<IActionResult> ConvertirAPedido(int id, [FromBody] DateOnly? fechaEntrega)
        {
            var cot = await _context.Cotizacions
                .Include(c => c.DetalleCotizacions)
                .FirstOrDefaultAsync(c => c.IdCotizacion == id);

            if (cot == null)
                return NotFound(new { mensaje = "Cotización no encontrada." });

            if (cot.Estado.Equals("Convertida", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { mensaje = "Esta cotización ya fue convertida a pedido." });

            var hoy = DateOnly.FromDateTime(DateTime.Now);
            var entrega = fechaEntrega ?? DateOnly.FromDateTime(DateTime.Now.AddDays(7));

            var pedido = new Pedido
            {
                IdCliente = cot.IdCliente,
                IdUsuario = cot.IdUsuario,
                IdCotizacion = cot.IdCotizacion,
                Estado = "Pendiente",
                Total = cot.Total
            };

            AsignarFechaSiExiste(pedido, new[] { "FechaPedido", "Fecha", "FechaCreacion" }, hoy);
            AsignarFechaSiExiste(pedido, new[] { "FechaEntregaEstimada", "FechaEntrega" }, entrega);

            foreach (var det in cot.DetalleCotizacions)
            {
                pedido.DetallePedidos.Add(new DetallePedido
                {
                    IdProducto = det.IdProducto,
                    Cantidad = det.Cantidad,
                    PrecioUnitario = det.PrecioUnitario,
                    Subtotal = det.Subtotal,
                    NotaPersonalizacion = det.NotaPersonalizacion
                });
            }

            cot.Estado = "Convertida";
            _context.Pedidos.Add(pedido);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = "Cotización convertida a pedido exitosamente.",
                idPedido = pedido.IdPedido
            });
        }

        // DELETE: api/Cotizaciones/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCotizacion(int id)
        {
            var cot = await _context.Cotizacions
                .Include(c => c.DetalleCotizacions)
                .FirstOrDefaultAsync(c => c.IdCotizacion == id);

            if (cot == null)
                return NotFound(new { mensaje = "Cotización no encontrada." });

            _context.DetalleCotizacions.RemoveRange(cot.DetalleCotizacions);
            _context.Cotizacions.Remove(cot);
            await _context.SaveChangesAsync();

            return Ok(new { mensaje = "Cotización eliminada correctamente." });
        }

        private static void AsignarFechaSiExiste(object entidad, string[] posiblesNombres, DateOnly valor)
        {
            var tipo = entidad.GetType();
            foreach (var nombre in posiblesNombres)
            {
                var prop = tipo.GetProperty(nombre, BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.CanWrite)
                {
                    if (prop.PropertyType == typeof(DateOnly) || prop.PropertyType == typeof(DateOnly?))
                    {
                        prop.SetValue(entidad, valor);
                        return;
                    }
                    if (prop.PropertyType == typeof(DateTime) || prop.PropertyType == typeof(DateTime?))
                    {
                        prop.SetValue(entidad, valor.ToDateTime(TimeOnly.MinValue));
                        return;
                    }
                }
            }
        }
    }

    public class CrearCotizacionDto
    {
        public int IdCliente { get; set; }
        public int IdUsuario { get; set; }
        public DateOnly Vigencia { get; set; }
        public string? DescripcionTrabajo { get; set; }
        public string? Estado { get; set; }
        public List<DetalleCotizacionInputDto> Detalles { get; set; } = new();
    }

    public class DetalleCotizacionInputDto
    {
        public int IdProducto { get; set; }
        public int Cantidad { get; set; }
        public string? NotaPersonalizacion { get; set; }
    }
}
