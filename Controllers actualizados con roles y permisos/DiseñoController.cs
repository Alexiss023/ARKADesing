using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    // Diseños que se suben para cada línea (detalle) de un pedido.
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class DisenoController : ControllerBase
    {
        private readonly ArkaDbContext _context;

        // Valores permitidos por CK_Diseno_estado en la base de datos
        private static readonly string[] EstadosValidos = { "pendiente", "aprobado", "rechazado" };

        public DisenoController(ArkaDbContext context)
        {
            _context = context;
        }

        private static DisenoDto ToDto(Diseno d) => new DisenoDto
        {
            IdDiseno = d.IdDiseno,
            IdDetalle = d.IdDetalle,
            IdUsuario = d.IdUsuario,
            ArchivoUrl = d.ArchivoUrl,
            Version = d.Version,
            EstadoAprobacion = d.EstadoAprobacion,
            FechaSubida = d.FechaSubida
        };

        // GET: api/Diseno
        // GET: api/Diseno?idDetalle=4      -> diseños de una línea del pedido
        // GET: api/Diseno?idPedido=2       -> diseños de todo un pedido
        // GET: api/Diseno?estado=pendiente -> filtra por estado
        [HttpGet]
        public async Task<ActionResult<List<DisenoDto>>> GetDisenos(
            [FromQuery] int? idDetalle, [FromQuery] int? idPedido, [FromQuery] string? estado)
        {
            var consulta = _context.Disenos.AsNoTracking().AsQueryable();

            if (idDetalle.HasValue)
                consulta = consulta.Where(d => d.IdDetalle == idDetalle.Value);

            if (idPedido.HasValue)
                consulta = consulta.Where(d => d.IdDetalleNavigation.IdPedido == idPedido.Value);

            if (!string.IsNullOrWhiteSpace(estado))
            {
                var e = estado.Trim().ToLowerInvariant();
                consulta = consulta.Where(d => d.EstadoAprobacion == e);
            }

            var disenos = await consulta
                .OrderBy(d => d.IdDetalle).ThenByDescending(d => d.Version)
                .ToListAsync();

            return disenos.Select(ToDto).ToList();
        }

        // GET: api/Diseno/5
        [HttpGet("{id}")]
        public async Task<ActionResult<DisenoDto>> GetDiseno(int id)
        {
            var diseno = await _context.Disenos.FindAsync(id);
            if (diseno == null) return NotFound();
            return ToDto(diseno);
        }

        // POST: api/Diseno
        // El usuario se toma del token. Si no se envía versión, se asigna la siguiente para ese detalle.
        [HttpPost]
        public async Task<ActionResult<DisenoDto>> PostDiseno(DisenoDto dto)
        {
            if (!await _context.DetallePedidos.AnyAsync(dp => dp.IdDetalle == dto.IdDetalle))
                return BadRequest("El detalle de pedido indicado no existe.");

            var idUsuario = ObtenerIdUsuario();
            if (idUsuario == null) return Unauthorized("No se pudo identificar al usuario del token.");

            var estado = string.IsNullOrWhiteSpace(dto.EstadoAprobacion)
                ? "pendiente"
                : dto.EstadoAprobacion.Trim().ToLowerInvariant();
            if (!EstadosValidos.Contains(estado))
                return BadRequest("Estado no válido. Use: pendiente, aprobado o rechazado.");

            int version = dto.Version;
            if (version <= 0)
            {
                var ultima = await _context.Disenos
                    .Where(d => d.IdDetalle == dto.IdDetalle)
                    .MaxAsync(d => (int?)d.Version) ?? 0;
                version = ultima + 1;
            }

            var diseno = new Diseno
            {
                IdDetalle = dto.IdDetalle,
                IdUsuario = idUsuario.Value,
                ArchivoUrl = dto.ArchivoUrl.Trim(),
                Version = version,
                EstadoAprobacion = estado,
                FechaSubida = DateTime.Now
            };

            _context.Disenos.Add(diseno);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetDiseno), new { id = diseno.IdDiseno }, ToDto(diseno));
        }

        // PUT: api/Diseno/5  -> actualiza archivo, versión o estado
        [HttpPut("{id}")]
        public async Task<IActionResult> PutDiseno(int id, DisenoDto dto)
        {
            if (id != dto.IdDiseno) return BadRequest("El id de la dirección no coincide con el del cuerpo.");

            var existente = await _context.Disenos.FindAsync(id);
            if (existente == null) return NotFound();

            if (!await _context.DetallePedidos.AnyAsync(dp => dp.IdDetalle == dto.IdDetalle))
                return BadRequest("El detalle de pedido indicado no existe.");

            var estado = (dto.EstadoAprobacion ?? existente.EstadoAprobacion).Trim().ToLowerInvariant();
            if (!EstadosValidos.Contains(estado))
                return BadRequest("Estado no válido. Use: pendiente, aprobado o rechazado.");

            existente.IdDetalle = dto.IdDetalle;
            existente.ArchivoUrl = dto.ArchivoUrl.Trim();
            if (dto.Version > 0) existente.Version = dto.Version;
            existente.EstadoAprobacion = estado;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        // PATCH: api/Diseno/5/estado
        // Aprobar o rechazar un diseño
        [HttpPatch("{id}/estado")]
        public async Task<IActionResult> CambiarEstado(
            int id,
            [FromBody] CambiarEstadoDisenoDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.EstadoAprobacion))
            {
                return BadRequest("Debe proporcionar un estado.");
            }

            var existente = await _context.Disenos.FindAsync(id);

            if (existente == null)
            {
                return NotFound("No se encontró el diseño.");
            }

            var estado = dto.EstadoAprobacion.Trim().ToLowerInvariant();

            if (!EstadosValidos.Contains(estado))
            {
                return BadRequest(
                    "Estado no válido. Use: pendiente, aprobado o rechazado."
                );
            }

            existente.EstadoAprobacion = estado;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/Diseno/5
        
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteDiseno(int id)
        {
            var diseno = await _context.Disenos.FindAsync(id);
            if (diseno == null) return NotFound();

            _context.Disenos.Remove(diseno);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private int? ObtenerIdUsuario()
        {
            var valor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(valor, out var id) ? id : null;
        }
    }

    public class DisenoDto
    {
        public int IdDiseno { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Indique un detalle de pedido válido.")]
        public int IdDetalle { get; set; }

        // Se toma del token al crear; en las respuestas muestra quién lo subió.
        public int IdUsuario { get; set; }

        [Required, StringLength(255)]
        public string ArchivoUrl { get; set; } = null!;

        // 0 = asignar automáticamente la siguiente versión
        [Range(0, int.MaxValue)]
        public int Version { get; set; }

        [StringLength(20)]
        public string? EstadoAprobacion { get; set; }

        public DateTime FechaSubida { get; set; }
    }

    public class CambiarEstadoDisenoDto
    {
        [Required, StringLength(20)]
        public string EstadoAprobacion { get; set; } = null!;
    }
}