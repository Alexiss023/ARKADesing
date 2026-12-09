using System.ComponentModel.DataAnnotations;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    [Authorize(Roles = "administrador,operador")]
    [Route("api/[controller]")]
    [ApiController]
    public class ProveedorController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        public ProveedorController(ArkaDbContext context)
        {
            _context = context;
        }

        private static ProveedorDto ToDto(Proveedor p) => new ProveedorDto
        {
            IdProveedor = p.IdProveedor,
            Nombre = p.Nombre,
            Telefono = p.Telefono,
            Correo = p.Correo
        };

        [HttpGet]
        public async Task<ActionResult<List<ProveedorDto>>> GetProveedores()
        {
            var proveedores = await _context.Proveedors.ToListAsync();
            return proveedores.Select(ToDto).ToList();
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ProveedorDto>> GetProveedor(int id)
        {
            var proveedor = await _context.Proveedors.FindAsync(id);
            if (proveedor == null) return NotFound();
            return ToDto(proveedor);
        }

        [HttpPost]
        public async Task<ActionResult<ProveedorDto>> PostProveedor(ProveedorDto dto)
        {
            var proveedor = new Proveedor
            {
                Nombre = dto.Nombre.Trim(),
                Telefono = dto.Telefono,
                Correo = dto.Correo
            };

            _context.Proveedors.Add(proveedor);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetProveedor), new { id = proveedor.IdProveedor }, ToDto(proveedor));
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> PutProveedor(int id, ProveedorDto dto)
        {
            if (id != dto.IdProveedor) return BadRequest("El id de la dirección no coincide con el del cuerpo.");

            var existente = await _context.Proveedors.FindAsync(id);
            if (existente == null) return NotFound();

            existente.Nombre = dto.Nombre.Trim();
            existente.Telefono = dto.Telefono;
            existente.Correo = dto.Correo;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProveedor(int id)
        {
            var proveedor = await _context.Proveedors.FindAsync(id);
            if (proveedor == null) return NotFound();

            try
            {
                _context.Proveedors.Remove(proveedor);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict("No se puede eliminar: el proveedor tiene insumos asociados.");
            }

            return NoContent();
        }
    }

    public class ProveedorDto
    {
        public int IdProveedor { get; set; }

        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(100, ErrorMessage = "El nombre no puede pasar de 100 caracteres.")]
        public string Nombre { get; set; } = null!;

        [RegularExpression(@"^[0-9+\- ]{8,20}$", ErrorMessage = "El teléfono solo puede llevar números, espacios, + o -, entre 8 y 20 caracteres.")]
        public string? Telefono { get; set; }

        [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
        [StringLength(100, ErrorMessage = "El correo no puede pasar de 100 caracteres.")]
        public string? Correo { get; set; }
    }
}