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
    public class CategoriaController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        public CategoriaController(ArkaDbContext context)
        {
            _context = context;
        }

        private static CategoriaDto ToDto(Categorium c) => new CategoriaDto
        {
            IdCategoria = c.IdCategoria,
            Nombre = c.Nombre,
            Descripcion = c.Descripcion
        };

        [HttpGet]
        public async Task<ActionResult<List<CategoriaDto>>> GetCategorias()
        {
            var categorias = await _context.Categoria.ToListAsync();
            return categorias.Select(ToDto).ToList();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<CategoriaDto>> GetCategoria(int id)
        {
            var categoria = await _context.Categoria.FindAsync(id);
            if (categoria == null) return NotFound();
            return ToDto(categoria);
        }

        
        [HttpPost]
        public async Task<ActionResult<CategoriaDto>> PostCategoria(CategoriaDto dto)
        {
            var nombre = dto.Nombre.Trim();

            if (await _context.Categoria.AnyAsync(c => c.Nombre == nombre))
                return Conflict("Ya existe una categoría con ese nombre.");

            var categoria = new Categorium
            {
                Nombre = nombre,
                Descripcion = dto.Descripcion
            };

            _context.Categoria.Add(categoria);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetCategoria), new { id = categoria.IdCategoria }, ToDto(categoria));
        }

        
        [HttpPut("{id}")]
        public async Task<IActionResult> PutCategoria(int id, CategoriaDto dto)
        {
            if (id != dto.IdCategoria) return BadRequest("El id de la dirección no coincide con el del cuerpo.");

            var existente = await _context.Categoria.FindAsync(id);
            if (existente == null) return NotFound();

            var nombre = dto.Nombre.Trim();

            if (await _context.Categoria.AnyAsync(c => c.Nombre == nombre && c.IdCategoria != id))
                return Conflict("Ya existe otra categoría con ese nombre.");

            existente.Nombre = nombre;
            existente.Descripcion = dto.Descripcion;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize(Roles = "administrador")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCategoria(int id)
        {
            var categoria = await _context.Categoria.FindAsync(id);
            if (categoria == null) return NotFound();

            try
            {
                _context.Categoria.Remove(categoria);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict("No se puede eliminar: la categoría tiene productos asociados.");
            }

            return NoContent();
        }
    }

    public class CategoriaDto
    {
        public int IdCategoria { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(60, ErrorMessage = "El nombre no puede pasar de 60 caracteres.")]
        public string Nombre { get; set; } = null!;

        [StringLength(200, ErrorMessage = "La descripción no puede pasar de 200 caracteres.")]
        public string? Descripcion { get; set; }
    }
}