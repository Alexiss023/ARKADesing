using System.ComponentModel.DataAnnotations;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    // Receta de cada producto: qué insumos lleva y cuánto de cada uno por unidad.
    // La llave es compuesta (id_producto + id_insumo), por eso las rutas usan los dos ids.
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class ProductoInsumoController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        public ProductoInsumoController(ArkaDbContext context)
        {
            _context = context;
        }

        // GET: api/ProductoInsumo
        [HttpGet]
        public async Task<ActionResult<List<ProductoInsumoDto>>> GetProductoInsumos()
        {
            return await _context.ProductoInsumos
                .AsNoTracking()
                .OrderBy(pi => pi.IdProducto).ThenBy(pi => pi.IdInsumo)
                .Select(pi => new ProductoInsumoDto
                {
                    IdProducto = pi.IdProducto,
                    Producto = pi.IdProductoNavigation.Nombre,
                    IdInsumo = pi.IdInsumo,
                    Insumo = pi.IdInsumoNavigation.Nombre,
                    UnidadMedida = pi.IdInsumoNavigation.UnidadMedida,
                    CantidadPorUnidad = pi.CantidadPorUnidad
                })
                .ToListAsync();
        }

        // GET: api/ProductoInsumo/producto/3  -> receta completa de un producto
        [HttpGet("producto/{idProducto}")]
        public async Task<ActionResult<List<ProductoInsumoDto>>> GetRecetaProducto(int idProducto)
        {
            if (!await _context.Productos.AnyAsync(p => p.IdProducto == idProducto))
                return NotFound("El producto indicado no existe.");

            return await _context.ProductoInsumos
                .AsNoTracking()
                .Where(pi => pi.IdProducto == idProducto)
                .OrderBy(pi => pi.IdInsumoNavigation.Nombre)
                .Select(pi => new ProductoInsumoDto
                {
                    IdProducto = pi.IdProducto,
                    Producto = pi.IdProductoNavigation.Nombre,
                    IdInsumo = pi.IdInsumo,
                    Insumo = pi.IdInsumoNavigation.Nombre,
                    UnidadMedida = pi.IdInsumoNavigation.UnidadMedida,
                    CantidadPorUnidad = pi.CantidadPorUnidad
                })
                .ToListAsync();
        }

        // GET: api/ProductoInsumo/3/5
        [HttpGet("{idProducto}/{idInsumo}")]
        public async Task<ActionResult<ProductoInsumoDto>> GetProductoInsumo(int idProducto, int idInsumo)
        {
            var dto = await _context.ProductoInsumos
                .AsNoTracking()
                .Where(pi => pi.IdProducto == idProducto && pi.IdInsumo == idInsumo)
                .Select(pi => new ProductoInsumoDto
                {
                    IdProducto = pi.IdProducto,
                    Producto = pi.IdProductoNavigation.Nombre,
                    IdInsumo = pi.IdInsumo,
                    Insumo = pi.IdInsumoNavigation.Nombre,
                    UnidadMedida = pi.IdInsumoNavigation.UnidadMedida,
                    CantidadPorUnidad = pi.CantidadPorUnidad
                })
                .FirstOrDefaultAsync();

            if (dto == null) return NotFound("Ese insumo no forma parte de la receta del producto.");
            return dto;
        }

        // POST: api/ProductoInsumo  -> agrega un insumo a la receta de un producto
        [Authorize(Roles = "administrador,operador")]
        [HttpPost]
        public async Task<ActionResult<ProductoInsumoDto>> PostProductoInsumo(ProductoInsumoDto dto)
        {
            var producto = await _context.Productos.FindAsync(dto.IdProducto);
            if (producto == null) return BadRequest("El producto indicado no existe.");

            var insumo = await _context.Insumos.FindAsync(dto.IdInsumo);
            if (insumo == null) return BadRequest("El insumo indicado no existe.");

            if (await _context.ProductoInsumos.AnyAsync(pi => pi.IdProducto == dto.IdProducto && pi.IdInsumo == dto.IdInsumo))
                return Conflict("Ese insumo ya está en la receta del producto. Use PUT para cambiar la cantidad.");

            var registro = new ProductoInsumo
            {
                IdProducto = dto.IdProducto,
                IdInsumo = dto.IdInsumo,
                CantidadPorUnidad = dto.CantidadPorUnidad
            };

            _context.ProductoInsumos.Add(registro);
            await _context.SaveChangesAsync();

            dto.Producto = producto.Nombre;
            dto.Insumo = insumo.Nombre;
            dto.UnidadMedida = insumo.UnidadMedida;

            return CreatedAtAction(nameof(GetProductoInsumo),
                new { idProducto = registro.IdProducto, idInsumo = registro.IdInsumo }, dto);
        }

        // PUT: api/ProductoInsumo/3/5  -> cambia la cantidad por unidad
        [Authorize(Roles = "administrador,operador")]
        [HttpPut("{idProducto}/{idInsumo}")]
        public async Task<IActionResult> PutProductoInsumo(int idProducto, int idInsumo, ProductoInsumoDto dto)
        {
            if (idProducto != dto.IdProducto || idInsumo != dto.IdInsumo)
                return BadRequest("Los ids de la dirección no coinciden con los del cuerpo.");

            var existente = await _context.ProductoInsumos.FindAsync(idProducto, idInsumo);
            if (existente == null) return NotFound("Ese insumo no forma parte de la receta del producto.");

            existente.CantidadPorUnidad = dto.CantidadPorUnidad;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        // DELETE: api/ProductoInsumo/3/5  -> quita un insumo de la receta
        [Authorize(Roles = "administrador")]
        [HttpDelete("{idProducto}/{idInsumo}")]
        public async Task<IActionResult> DeleteProductoInsumo(int idProducto, int idInsumo)
        {
            var existente = await _context.ProductoInsumos.FindAsync(idProducto, idInsumo);
            if (existente == null) return NotFound("Ese insumo no forma parte de la receta del producto.");

            _context.ProductoInsumos.Remove(existente);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }

    public class ProductoInsumoDto
    {
        [Range(1, int.MaxValue, ErrorMessage = "Indique un producto válido.")]
        public int IdProducto { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Indique un insumo válido.")]
        public int IdInsumo { get; set; }

        [Range(0.01, 99999999.99, ErrorMessage = "La cantidad por unidad debe ser mayor que 0.")]
        public decimal CantidadPorUnidad { get; set; }

        // Solo de lectura (se llenan en las respuestas)
        public string? Producto { get; set; }
        public string? Insumo { get; set; }
        public string? UnidadMedida { get; set; }
    }
}