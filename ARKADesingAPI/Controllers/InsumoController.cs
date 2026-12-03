using System.ComponentModel.DataAnnotations;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace ARKADesingAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class InsumoController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        public InsumoController(ArkaDbContext context)
        {
            _context = context;
        }

        private static InsumoDto ToDto(Insumo i) => new InsumoDto
        {
            IdInsumo = i.IdInsumo,
            IdProveedor = i.IdProveedor,
            Nombre = i.Nombre,
            UnidadMedida = i.UnidadMedida,
            Existencia = i.Existencia,
            ExistenciaMinima = i.ExistenciaMinima
        };

        [HttpGet]
        public async Task<ActionResult<List<InsumoDto>>> GetInsumos()
        {
            var insumos = await _context.Insumos.ToListAsync();
            return insumos.Select(ToDto).ToList();
        }

        // GET: api/Insumo/alertas  -> insumos con existencia por debajo del mínimo (KAN-74)
        // Ordenados del más crítico (menor porcentaje de existencia) al menos crítico.
        [HttpGet("alertas")]
        public async Task<ActionResult<List<InsumoAlertaDto>>> GetAlertas()
        {
            var bajos = await _context.Insumos
                .AsNoTracking()
                .Where(i => i.Existencia < i.ExistenciaMinima)
                .Select(i => new
                {
                    i.IdInsumo,
                    i.Nombre,
                    i.UnidadMedida,
                    i.Existencia,
                    i.ExistenciaMinima,
                    i.IdProveedor,
                    Proveedor = i.IdProveedorNavigation.Nombre,
                    i.IdProveedorNavigation.Telefono,
                    i.IdProveedorNavigation.Correo
                })
                .ToListAsync();

            return bajos
                .Select(i => new InsumoAlertaDto
                {
                    IdInsumo = i.IdInsumo,
                    Nombre = i.Nombre,
                    UnidadMedida = i.UnidadMedida,
                    Existencia = i.Existencia,
                    ExistenciaMinima = i.ExistenciaMinima,
                    Faltante = i.ExistenciaMinima - i.Existencia,
                    PorcentajeExistencia = i.ExistenciaMinima > 0
                        ? Math.Round(i.Existencia * 100 / i.ExistenciaMinima, 1)
                        : 0,
                    Nivel = i.Existencia <= 0 ? "agotado"
                          : i.Existencia < i.ExistenciaMinima / 2 ? "critico"
                          : "bajo",
                    IdProveedor = i.IdProveedor,
                    Proveedor = i.Proveedor,
                    TelefonoProveedor = i.Telefono,
                    CorreoProveedor = i.Correo
                })
                .OrderBy(a => a.PorcentajeExistencia)
                .ToList();
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<InsumoDto>> GetInsumo(int id)
        {
            var insumo = await _context.Insumos.FindAsync(id);
            if (insumo == null) return NotFound();
            return ToDto(insumo);
        }

        [Authorize(Roles = "administrador,operador")]
        [HttpPost]
        public async Task<ActionResult<InsumoDto>> PostInsumo(InsumoDto dto)
        {
            if (!await _context.Proveedors.AnyAsync(p => p.IdProveedor == dto.IdProveedor))
                return BadRequest("El proveedor indicado no existe.");

            var insumo = new Insumo
            {
                IdProveedor = dto.IdProveedor,
                Nombre = dto.Nombre,
                UnidadMedida = dto.UnidadMedida,
                Existencia = dto.Existencia,
                ExistenciaMinima = dto.ExistenciaMinima
            };

            _context.Insumos.Add(insumo);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetInsumo), new { id = insumo.IdInsumo }, ToDto(insumo));
        }

        [Authorize(Roles = "administrador,operador")]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> PutInsumo(int id, InsumoDto dto)
        {
            if (id != dto.IdInsumo) return BadRequest("El id de la dirección no coincide con el del cuerpo.");

            var existente = await _context.Insumos.FindAsync(id);
            if (existente == null) return NotFound();

            if (!await _context.Proveedors.AnyAsync(p => p.IdProveedor == dto.IdProveedor))
                return BadRequest("El proveedor indicado no existe.");

            existente.IdProveedor = dto.IdProveedor;
            existente.Nombre = dto.Nombre;
            existente.UnidadMedida = dto.UnidadMedida;
            existente.Existencia = dto.Existencia;
            existente.ExistenciaMinima = dto.ExistenciaMinima;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize(Roles = "administrador")]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteInsumo(int id)
        {
            var insumo = await _context.Insumos.FindAsync(id);
            if (insumo == null) return NotFound();

            try
            {
                _context.Insumos.Remove(insumo);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict("No se puede eliminar: el insumo se usa en recetas de productos o tiene movimientos de inventario.");
            }

            return NoContent();
        }
    }

    public class InsumoDto
    {
        public int IdInsumo { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Indique un proveedor válido.")]
        public int IdProveedor { get; set; }

        [Required, StringLength(100)]
        public string Nombre { get; set; } = null!;

        [Required, StringLength(20)]
        public string UnidadMedida { get; set; } = null!;

        [Range(0, 99999999.99)]
        public decimal Existencia { get; set; }

        [Range(0, 99999999.99)]
        public decimal ExistenciaMinima { get; set; }
    }

    public class InsumoAlertaDto
    {
        public int IdInsumo { get; set; }
        public string Nombre { get; set; } = null!;
        public string UnidadMedida { get; set; } = null!;
        public decimal Existencia { get; set; }
        public decimal ExistenciaMinima { get; set; }
        public decimal Faltante { get; set; }
        public decimal PorcentajeExistencia { get; set; }
        // agotado (0), critico (menos de la mitad del mínimo) o bajo
        public string Nivel { get; set; } = null!;
        public int IdProveedor { get; set; }
        public string Proveedor { get; set; } = null!;
        public string? TelefonoProveedor { get; set; }
        public string? CorreoProveedor { get; set; }
    }
}
