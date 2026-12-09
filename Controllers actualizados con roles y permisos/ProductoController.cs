using System.ComponentModel.DataAnnotations;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ProductoController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        public ProductoController(ArkaDbContext context)
        {
            _context = context;
        }

        private static ProductoDto ToDto(Producto p) => new ProductoDto
        {
            IdProducto = p.IdProducto,
            IdCategoria = p.IdCategoria,
            Nombre = p.Nombre,
            Descripcion = p.Descripcion,
            Tecnica = p.Tecnica,
            PrecioBase = p.PrecioBase,
            Activo = p.Activo
        };

        [HttpGet]
        public async Task<ActionResult<List<ProductoDto>>> GetProductos()
        {
            var productos = await _context.Productos.ToListAsync();
            return productos.Select(ToDto).ToList();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ProductoDto>> GetProducto(int id)
        {
            var producto = await _context.Productos.FindAsync(id);
            if (producto == null) return NotFound();
            return ToDto(producto);
        }

        [HttpPost]
        public async Task<ActionResult<ProductoDto>> PostProducto(ProductoDto dto)
        {
            if (!await _context.Categoria.AnyAsync(c => c.IdCategoria == dto.IdCategoria))
                return BadRequest("La categoría indicada no existe.");

            var producto = new Producto
            {
                IdCategoria = dto.IdCategoria,
                Nombre = dto.Nombre,
                Descripcion = dto.Descripcion,
                Tecnica = dto.Tecnica,
                PrecioBase = dto.PrecioBase,
                Activo = dto.Activo
            };

            _context.Productos.Add(producto);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetProducto), new { id = producto.IdProducto }, ToDto(producto));
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutProducto(int id, ProductoDto dto)
        {
            if (id != dto.IdProducto) return BadRequest("El id de la dirección no coincide con el del cuerpo.");

            var existente = await _context.Productos.FindAsync(id);
            if (existente == null) return NotFound();

            if (!await _context.Categoria.AnyAsync(c => c.IdCategoria == dto.IdCategoria))
                return BadRequest("La categoría indicada no existe.");

            existente.IdCategoria = dto.IdCategoria;
            existente.Nombre = dto.Nombre;
            existente.Descripcion = dto.Descripcion;
            existente.Tecnica = dto.Tecnica;
            existente.PrecioBase = dto.PrecioBase;
            existente.Activo = dto.Activo;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProducto(int id)
        {
            var producto = await _context.Productos.FindAsync(id);
            if (producto == null) return NotFound();

            try
            {
                _context.Productos.Remove(producto);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict("No se puede eliminar: el producto está en cotizaciones, pedidos o recetas. Desactívelo con PUT (activo = false).");
            }

            return NoContent();
        }
    }

    public class ProductoDto
    {
        public int IdProducto { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Indique una categoría válida.")]
        public int IdCategoria { get; set; }

        [Required, StringLength(100)]
        public string Nombre { get; set; } = null!;

        [StringLength(255)]
        public string? Descripcion { get; set; }

        [Required]
        [RegularExpression("^(sublimacion|vinil|impresion)$", ErrorMessage = "La técnica debe ser sublimacion, vinil o impresion.")]
        public string Tecnica { get; set; } = null!;

        [Range(0.01, 99999999.99, ErrorMessage = "El precio debe ser mayor que cero.")]
        public decimal PrecioBase { get; set; }

        public bool Activo { get; set; } = true;
    }
}