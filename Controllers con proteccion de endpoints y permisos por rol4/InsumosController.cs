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

        [HttpGet("{id}")]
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
        [HttpPut("{id}")]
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
        [HttpDelete("{id}")]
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
}