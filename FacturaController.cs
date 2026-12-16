using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ARKADesingAPI.Models;

namespace ARKADesingAPI.Controllers
{
    public class GenerarFacturaDto
    {
        public int IdPedido { get; set; }
        public string? RtnCliente { get; set; }
        public string? NombreCliente { get; set; }
        public bool IncluyeIsv { get; set; } = true;
    }

    [Authorize]
    [Route("api/[controller]")]
    [Route("api/Facturas")]
    [ApiController]
    public class FacturaController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        // Datos fiscales base de la empresa (puedes editarlos según tu CAI real)
        private const string RtnEmpresa = "0801-9026-123456";
        private const string CaiAutorizado = "35B9A1-8F24C0-4D11E9-7A30B2-9C14F8-21";

        public FacturaController(ArkaDbContext context)
        {
            _context = context;
        }

        private static string LeerRtnCliente(object? cliente)
        {
            if (cliente == null) return "";
            var tipo = cliente.GetType();
            foreach (var prop in new[] { "Rtn", "RTN", "Documento", "Identidad", "Nit" })
            {
                var p = tipo.GetProperty(prop);
                if (p != null)
                {
                    var val = p.GetValue(cliente)?.ToString();
                    if (!string.IsNullOrWhiteSpace(val)) return val;
                }
            }
            return "";
        }

        // GET: api/Facturas/pedido/5
        [HttpGet("pedido/{idPedido}")]
        public async Task<ActionResult<object>> GetFacturaPorPedido(int idPedido)
        {
            var factura = await _context.Facturas
                .FirstOrDefaultAsync(f => f.IdPedido == idPedido);

            if (factura == null)
                return NotFound(new { mensaje = "Este pedido aún no tiene factura emitida." });

            var detalles = await _context.DetallePedidos
                .Include(d => d.IdProductoNavigation)
                .Where(d => d.IdPedido == idPedido)
                .Select(d => new
                {
                    Producto = d.IdProductoNavigation != null ? d.IdProductoNavigation.Nombre : $"Producto #{d.IdProducto}",
                    d.Cantidad,
                    d.PrecioUnitario,
                    d.Subtotal,
                    d.NotaPersonalizacion
                })
                .ToListAsync();

            return Ok(new
            {
                factura.IdFactura,
                factura.IdPedido,
                factura.NumeroFactura,
                factura.Cai,
                rtnEmpresa = RtnEmpresa,
                empresa = "ARKA DESING",
                factura.RtnCliente,
                factura.NombreCliente,
                fechaEmision = factura.FechaEmision.ToString("yyyy-MM-dd HH:mm"),
                factura.Subtotal,
                factura.Isv,
                factura.Total,
                factura.Estado,
                detalles
            });
        }

        // POST: api/Facturas
        [Authorize(Roles = "admin,administrador,vendedor,cajero")]
        [HttpPost]
        public async Task<ActionResult<object>> EmitirFactura([FromBody] GenerarFacturaDto dto)
        {
            if (dto == null || dto.IdPedido <= 0)
                return BadRequest(new { mensaje = "Debes indicar un pedido válido." });

            var existente = await _context.Facturas.FirstOrDefaultAsync(f => f.IdPedido == dto.IdPedido);
            if (existente != null)
                return Ok(new { mensaje = "El pedido ya contaba con factura.", idFactura = existente.IdFactura, numeroFactura = existente.NumeroFactura });

            var pedido = await _context.Pedidos
                .Include(p => p.IdClienteNavigation)
                .FirstOrDefaultAsync(p => p.IdPedido == dto.IdPedido);

            if (pedido == null)
                return NotFound(new { mensaje = $"El pedido #{dto.IdPedido} no existe." });

            int ultimoId = await _context.Facturas.AnyAsync()
                ? await _context.Facturas.MaxAsync(f => f.IdFactura)
                : 0;

            string numeroCorrelativo = $"000-001-01-{(ultimoId + 1):D8}";

            string nombreCli = !string.IsNullOrWhiteSpace(dto.NombreCliente)
                ? dto.NombreCliente.Trim()
                : (pedido.IdClienteNavigation?.Nombre ?? $"Cliente #{pedido.IdCliente}");

            string rtnCli = !string.IsNullOrWhiteSpace(dto.RtnCliente)
                ? dto.RtnCliente.Trim()
                : LeerRtnCliente(pedido.IdClienteNavigation);

            if (string.IsNullOrWhiteSpace(rtnCli))
                rtnCli = "C/F";

            decimal total = pedido.Total;
            decimal subtotal = dto.IncluyeIsv ? Math.Round(total / 1.15m, 2) : total;
            decimal isv = dto.IncluyeIsv ? Math.Round(total - subtotal, 2) : 0m;

            var factura = new Factura
            {
                IdPedido = pedido.IdPedido,
                NumeroFactura = numeroCorrelativo,
                Cai = CaiAutorizado,
                RtnCliente = rtnCli,
                NombreCliente = nombreCli,
                FechaEmision = DateTime.Now,
                Subtotal = subtotal,
                Isv = isv,
                Total = total,
                Estado = "emitida"
            };

            _context.Facturas.Add(factura);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = $"Factura {factura.NumeroFactura} emitida correctamente.",
                idFactura = factura.IdFactura,
                numeroFactura = factura.NumeroFactura
            });
        }
    }
}
