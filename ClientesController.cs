using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ARKADesingAPI.Models;

namespace ARKADesingAPI.Controllers
{
    [Route("api/[controller]")]
    [Route("api/Cliente")]
    [ApiController]
    public class ClientesController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        public ClientesController(ArkaDbContext context)
        {
            _context = context;
        }

        // GET: api/Clientes
        [HttpGet]
        public async Task<ActionResult<IEnumerable<object>>> GetClientes()
        {
            var clientes = await _context.Clientes
                .OrderByDescending(c => c.IdCliente)
                .Select(c => new
                {
                    c.IdCliente,
                    c.Nombre,
                    c.Tipo,
                    c.Rtn,
                    c.Telefono,
                    c.Correo,
                    c.Direccion
                })
                .ToListAsync();

            return Ok(clientes);
        }

        // GET: api/Clientes/5
        [HttpGet("{id}")]
        public async Task<ActionResult<object>> GetCliente(int id)
        {
            var cliente = await _context.Clientes
                .Where(c => c.IdCliente == id)
                .Select(c => new
                {
                    c.IdCliente,
                    c.Nombre,
                    c.Tipo,
                    c.Rtn,
                    c.Telefono,
                    c.Correo,
                    c.Direccion
                })
                .FirstOrDefaultAsync();

            if (cliente == null)
                return NotFound(new { mensaje = "Cliente no encontrado." });

            return Ok(cliente);
        }

        // POST: api/Clientes
        [HttpPost]
        public async Task<ActionResult> PostCliente([FromBody] ClienteDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Nombre))
                return BadRequest(new { mensaje = "El nombre del cliente es obligatorio." });

            var nuevoCliente = new Cliente
            {
                Nombre = dto.Nombre.Trim(),
                Tipo = string.IsNullOrWhiteSpace(dto.Tipo) ? "persona" : dto.Tipo.Trim().ToLower(),
                Rtn = string.IsNullOrWhiteSpace(dto.Rtn) ? null : dto.Rtn.Trim(),
                Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim(),
                Correo = string.IsNullOrWhiteSpace(dto.Correo) ? null : dto.Correo.Trim(),
                Direccion = string.IsNullOrWhiteSpace(dto.Direccion) ? null : dto.Direccion.Trim()
            };

            _context.Clientes.Add(nuevoCliente);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                mensaje = "Cliente registrado correctamente.",
                idCliente = nuevoCliente.IdCliente
            });
        }

        // PUT: api/Clientes/5
        [HttpPut("{id}")]
        public async Task<IActionResult> PutCliente(int id, [FromBody] ClienteDto dto)
        {
            var cliente = await _context.Clientes.FindAsync(id);
            if (cliente == null)
                return NotFound(new { mensaje = "Cliente no encontrado." });

            if (string.IsNullOrWhiteSpace(dto.Nombre))
                return BadRequest(new { mensaje = "El nombre del cliente es obligatorio." });

            cliente.Nombre = dto.Nombre.Trim();
            cliente.Tipo = string.IsNullOrWhiteSpace(dto.Tipo) ? "persona" : dto.Tipo.Trim().ToLower();
            cliente.Rtn = string.IsNullOrWhiteSpace(dto.Rtn) ? null : dto.Rtn.Trim();
            cliente.Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim();
            cliente.Correo = string.IsNullOrWhiteSpace(dto.Correo) ? null : dto.Correo.Trim();
            cliente.Direccion = string.IsNullOrWhiteSpace(dto.Direccion) ? null : dto.Direccion.Trim();

            await _context.SaveChangesAsync();

            return Ok(new { mensaje = "Cliente actualizado correctamente." });
        }

        // DELETE: api/Clientes/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCliente(int id)
        {
            var cliente = await _context.Clientes.FindAsync(id);
            if (cliente == null)
                return NotFound(new { mensaje = "Cliente no encontrado." });

            try
            {
                _context.Clientes.Remove(cliente);
                await _context.SaveChangesAsync();
                return Ok(new { mensaje = "Cliente eliminado correctamente." });
            }
            catch (DbUpdateException)
            {
                return BadRequest(new
                {
                    mensaje = "No se puede eliminar el cliente porque tiene cotizaciones o pedidos asociados."
                });
            }
        }
    }

    public class ClienteDto
    {
        public string Nombre { get; set; } = string.Empty;
        public string Tipo { get; set; } = "persona";
        public string? Rtn { get; set; }
        public string? Telefono { get; set; }
        public string? Correo { get; set; }
        public string? Direccion { get; set; }
    }
}
