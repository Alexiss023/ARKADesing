using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    // KAN-87: descuento automático de insumos cuando un pedido pasa a producción.
    //
    // Cómo se calcula: por cada línea del pedido (Detalle_Pedido) se busca la receta del
    // producto (Producto_Insumo) y se multiplica cantidad del pedido × cantidad por unidad.
    // Se suman los requerimientos por insumo y, si todo alcanza, en una sola operación:
    //   - se resta la existencia de cada insumo,
    //   - se registra una salida en Movimiento_Inventario ligada al pedido,
    //   - el pedido pasa al estado "en produccion" y se agrega al historial.
    // Si algún insumo no alcanza, no se descuenta nada.
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ProduccionController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        // Estado permitido por CK_Pedido_estado en la base de datos
        public const string EstadoProduccion = "en produccion";

        // Texto con el que se marcan las salidas automáticas (sirve para no descontar dos veces)
        public const string PrefijoMotivo = "Producción pedido #";

        public ProduccionController(ArkaDbContext context)
        {
            _context = context;
        }

        // GET: api/Produccion/pedido/3/requerimientos
        // Vista previa: qué insumos y cuánto se descontaría, y si la existencia alcanza.
        [HttpGet("pedido/{idPedido:int}/requerimientos")]
        public async Task<ActionResult<RequerimientosProduccionDto>> GetRequerimientos(int idPedido)
        {
            var pedido = await _context.Pedidos.AsNoTracking().FirstOrDefaultAsync(p => p.IdPedido == idPedido);
            if (pedido == null) return NotFound("El pedido indicado no existe.");

            var resultado = await CalcularRequerimientosAsync(idPedido);
            resultado.IdPedido = idPedido;
            resultado.EstadoActual = pedido.Estado;
            resultado.YaDescontado = await YaFueDescontadoAsync(idPedido);
            return resultado;
        }

        // POST: api/Produccion/pedido/3/iniciar
        // Pasa el pedido a producción y descuenta los insumos.
        [Authorize(Roles = "administrador,operador")]
        [HttpPost("pedido/{idPedido:int}/iniciar")]
        public async Task<ActionResult<RequerimientosProduccionDto>> IniciarProduccion(int idPedido, [FromBody] IniciarProduccionDto? dto)
        {
            var pedido = await _context.Pedidos.FirstOrDefaultAsync(p => p.IdPedido == idPedido);
            if (pedido == null) return NotFound("El pedido indicado no existe.");

            var estadoActual = (pedido.Estado ?? "").Trim().ToLowerInvariant();
            if (estadoActual == EstadoProduccion || estadoActual == "listo" || estadoActual == "entregado")
                return Conflict($"El pedido ya está en estado '{pedido.Estado}', no se puede iniciar producción otra vez.");

            if (await YaFueDescontadoAsync(idPedido))
                return Conflict("Los insumos de este pedido ya fueron descontados anteriormente.");

            var idUsuario = ObtenerIdUsuario();
            if (idUsuario == null) return Unauthorized("No se pudo identificar al usuario del token.");

            var calculo = await CalcularRequerimientosAsync(idPedido);
            calculo.IdPedido = idPedido;

            if (calculo.Insumos.Count == 0)
                return BadRequest(new
                {
                    mensaje = "El pedido no tiene insumos que descontar. Revise que sus productos tengan receta.",
                    calculo.ProductosSinReceta
                });

            if (!calculo.ExistenciaSuficiente)
                return Conflict(new
                {
                    mensaje = "Existencia insuficiente. No se descontó ningún insumo.",
                    faltantes = calculo.Insumos.Where(i => !i.Suficiente)
                });

            var ids = calculo.Insumos.Select(i => i.IdInsumo).ToList();
            var insumos = await _context.Insumos.Where(i => ids.Contains(i.IdInsumo)).ToListAsync();
            var ahora = DateTime.Now;

            foreach (var req in calculo.Insumos)
            {
                var insumo = insumos.First(i => i.IdInsumo == req.IdInsumo);
                insumo.Existencia -= req.Requerido;

                _context.MovimientoInventarios.Add(new MovimientoInventario
                {
                    IdInsumo = insumo.IdInsumo,
                    IdUsuario = idUsuario.Value,
                    IdPedido = idPedido,
                    Tipo = "salida",
                    Cantidad = req.Requerido,
                    Fecha = ahora,
                    Motivo = $"{PrefijoMotivo}{idPedido}"
                });

                req.ExistenciaResultante = insumo.Existencia;
                req.BajoMinimo = insumo.Existencia < insumo.ExistenciaMinima;
            }

            pedido.Estado = EstadoProduccion;
            _context.HistorialEstadoPedidos.Add(new HistorialEstadoPedido
            {
                IdPedido = idPedido,
                IdUsuario = idUsuario.Value,
                Estado = EstadoProduccion,
                Fecha = ahora,
                Observacion = string.IsNullOrWhiteSpace(dto?.Observacion)
                    ? "Inicio de producción con descuento automático de insumos."
                    : dto!.Observacion!.Trim()
            });

            // Un solo SaveChanges: existencias, movimientos, estado e historial se guardan juntos.
            await _context.SaveChangesAsync();

            calculo.EstadoActual = pedido.Estado;
            calculo.YaDescontado = true;
            return Ok(calculo);
        }

        // ---------------------------------------------------------------------

        private Task<bool> YaFueDescontadoAsync(int idPedido)
        {
            var motivo = $"{PrefijoMotivo}{idPedido}";
            return _context.MovimientoInventarios.AnyAsync(m =>
                m.IdPedido == idPedido && m.Tipo == "salida" && m.Motivo == motivo);
        }

        private async Task<RequerimientosProduccionDto> CalcularRequerimientosAsync(int idPedido)
        {
            var lineas = await _context.DetallePedidos
                .AsNoTracking()
                .Where(d => d.IdPedido == idPedido)
                .Select(d => new { d.IdProducto, Producto = d.IdProductoNavigation.Nombre, d.Cantidad })
                .ToListAsync();

            var idsProducto = lineas.Select(l => l.IdProducto).Distinct().ToList();

            var recetas = await _context.ProductoInsumos
                .AsNoTracking()
                .Where(pi => idsProducto.Contains(pi.IdProducto))
                .Select(pi => new
                {
                    pi.IdProducto,
                    pi.IdInsumo,
                    pi.CantidadPorUnidad,
                    Insumo = pi.IdInsumoNavigation.Nombre,
                    pi.IdInsumoNavigation.UnidadMedida,
                    pi.IdInsumoNavigation.Existencia,
                    pi.IdInsumoNavigation.ExistenciaMinima
                })
                .ToListAsync();

            var sinReceta = lineas
                .Where(l => !recetas.Any(r => r.IdProducto == l.IdProducto))
                .Select(l => l.Producto)
                .Distinct()
                .ToList();

            var requerimientos = (
                from l in lineas
                join r in recetas on l.IdProducto equals r.IdProducto
                group new { l, r } by new { r.IdInsumo, r.Insumo, r.UnidadMedida, r.Existencia, r.ExistenciaMinima } into g
                select new RequerimientoInsumoDto
                {
                    IdInsumo = g.Key.IdInsumo,
                    Insumo = g.Key.Insumo,
                    UnidadMedida = g.Key.UnidadMedida,
                    Requerido = g.Sum(x => x.l.Cantidad * x.r.CantidadPorUnidad),
                    Disponible = g.Key.Existencia,
                    ExistenciaMinima = g.Key.ExistenciaMinima
                })
                .OrderBy(r => r.Insumo)
                .ToList();

            foreach (var r in requerimientos)
            {
                r.Suficiente = r.Disponible >= r.Requerido;
                r.Faltante = r.Suficiente ? 0 : r.Requerido - r.Disponible;
            }

            return new RequerimientosProduccionDto
            {
                Insumos = requerimientos,
                ProductosSinReceta = sinReceta,
                ExistenciaSuficiente = requerimientos.All(r => r.Suficiente)
            };
        }

        private int? ObtenerIdUsuario()
        {
            var valor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(valor, out var id) ? id : null;
        }
    }

    public class IniciarProduccionDto
    {
        [StringLength(200)]
        public string? Observacion { get; set; }
    }

    public class RequerimientosProduccionDto
    {
        public int IdPedido { get; set; }
        public string? EstadoActual { get; set; }
        public bool YaDescontado { get; set; }
        public bool ExistenciaSuficiente { get; set; }
        public List<RequerimientoInsumoDto> Insumos { get; set; } = new();
        public List<string> ProductosSinReceta { get; set; } = new();
    }

    public class RequerimientoInsumoDto
    {
        public int IdInsumo { get; set; }
        public string Insumo { get; set; } = null!;
        public string UnidadMedida { get; set; } = null!;
        public decimal Requerido { get; set; }
        public decimal Disponible { get; set; }
        public decimal ExistenciaMinima { get; set; }
        public bool Suficiente { get; set; }
        public decimal Faltante { get; set; }
        public decimal? ExistenciaResultante { get; set; }
        public bool? BajoMinimo { get; set; }
    }
}
