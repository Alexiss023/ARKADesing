using Microsoft.AspNetCore.Authorization;
using ARKADesingAPI.DTOs;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class UsuariosController : ControllerBase
    {
        private readonly ArkaDbContext _context;
        private readonly IPasswordHasher<Usuario> _passwordHasher;

        private static readonly HashSet<string> RolesPermitidos =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "administrador",
                "vendedor",
                "disenador",
                "operador"
            };

        public UsuariosController(
            ArkaDbContext context,
            IPasswordHasher<Usuario> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        // GET: api/Usuarios
        // Consultar todos los usuarios
        [HttpGet]
        public async Task<ActionResult<IEnumerable<UsuarioRespuestaDto>>> GetUsuarios()
        {
            var usuarios = await _context.Usuarios
                .AsNoTracking()
                .OrderBy(u => u.Nombre)
                .Select(u => new UsuarioRespuestaDto
                {
                    IdUsuario = u.IdUsuario,
                    Nombre = u.Nombre,
                    Correo = u.Correo,
                    Rol = u.Rol,
                    Activo = u.Activo
                })
                .ToListAsync();

            return Ok(usuarios);
        }

        // GET: api/Usuarios/5
        // Consultar un usuario por ID
        [HttpGet("{id}")]
        public async Task<ActionResult<UsuarioRespuestaDto>> GetUsuario(int id)
        {
            var usuario = await _context.Usuarios
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.IdUsuario == id);

            if (usuario == null)
            {
                return NotFound(new
                {
                    mensaje = "Usuario no encontrado."
                });
            }

            return Ok(MapearUsuario(usuario));
        }

        // POST: api/Usuarios
        // Registrar un nuevo usuario
        [Authorize(Roles = "administrador,vendedor")]
        [HttpPost]
        public async Task<ActionResult<UsuarioRespuestaDto>> PostUsuario(
            CrearUsuarioDto dto)
        {
            string correo = dto.Correo.Trim().ToLowerInvariant();
            string rol = dto.Rol.Trim().ToLowerInvariant();

            if (!RolesPermitidos.Contains(rol))
            {
                return BadRequest(new
                {
                    mensaje = "El rol ingresado no es válido.",
                    rolesPermitidos = RolesPermitidos
                });
            }

            bool correoExiste = await _context.Usuarios
                .AnyAsync(u => u.Correo == correo);

            if (correoExiste)
            {
                return Conflict(new
                {
                    mensaje = "Ya existe un usuario con ese correo."
                });
            }

            var usuario = new Usuario
            {
                Nombre = dto.Nombre.Trim(),
                Correo = correo,
                Rol = rol,
                Activo = true
            };

            // Proteger la contraseña mediante hash
            usuario.ContrasenaHash = _passwordHasher.HashPassword(
                usuario,
                dto.Contrasena
            );

            _context.Usuarios.Add(usuario);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (EsDuplicado(ex))
            {
                return Conflict(new
                {
                    mensaje = "Ya existe un usuario con ese correo."
                });
            }

            return CreatedAtAction(
                nameof(GetUsuario),
                new { id = usuario.IdUsuario },
                MapearUsuario(usuario)
            );
        }

        // PUT: api/Usuarios/5
        // Actualizar información de un usuario
        [Authorize(Roles = "administrador,vendedor")]
        [HttpPut("{id}")]
        public async Task<IActionResult> PutUsuario(
            int id,
            ActualizarUsuarioDto dto)
        {
            var usuario = await _context.Usuarios.FindAsync(id);

            if (usuario == null)
            {
                return NotFound(new
                {
                    mensaje = "Usuario no encontrado."
                });
            }

            string correo = dto.Correo.Trim().ToLowerInvariant();
            string rol = dto.Rol.Trim().ToLowerInvariant();

            if (!RolesPermitidos.Contains(rol))
            {
                return BadRequest(new
                {
                    mensaje = "El rol ingresado no es válido.",
                    rolesPermitidos = RolesPermitidos
                });
            }

            bool correoExiste = await _context.Usuarios
                .AnyAsync(u =>
                    u.Correo == correo &&
                    u.IdUsuario != id);

            if (correoExiste)
            {
                return Conflict(new
                {
                    mensaje = "El correo ya pertenece a otro usuario."
                });
            }

            usuario.Nombre = dto.Nombre.Trim();
            usuario.Correo = correo;
            usuario.Rol = rol;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (EsDuplicado(ex))
            {
                return Conflict(new
                {
                    mensaje = "El correo ya pertenece a otro usuario."
                });
            }

            return NoContent();
        }

        // DELETE: api/Usuarios/5
        // Eliminar un usuario sin registros relacionados
        [Authorize(Roles = "administrador")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUsuario(int id)
        {
            var usuario = await _context.Usuarios.FindAsync(id);

            if (usuario == null)
            {
                return NotFound(new
                {
                    mensaje = "Usuario no encontrado."
                });
            }

            // Verificar si el usuario tiene registros relacionados
            bool tieneRegistros =
                await _context.Cotizacions.AnyAsync(c => c.IdUsuario == id) ||
                await _context.Disenos.AnyAsync(d => d.IdUsuario == id) ||
                await _context.HistorialEstadoPedidos.AnyAsync(h => h.IdUsuario == id) ||
                await _context.MovimientoInventarios.AnyAsync(m => m.IdUsuario == id) ||
                await _context.Pedidos.AnyAsync(p => p.IdUsuario == id);

            if (tieneRegistros)
            {
                return Conflict(new
                {
                    mensaje = "No se puede eliminar este usuario porque tiene registros relacionados. Se debe conservar su historial."
                });
            }

            _context.Usuarios.Remove(usuario);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                return Conflict(new
                {
                    mensaje = "No se puede eliminar el usuario porque existen registros relacionados."
                });
            }

            return NoContent();
        }

        // PATCH: api/Usuarios/5/desactivar
        // Desactivar un usuario

        [Authorize(Roles = "administrador")]
        [HttpPatch("{id}/desactivar")]
        public async Task<IActionResult> DesactivarUsuario(int id)
        {
            var usuario = await _context.Usuarios.FindAsync(id);

            if (usuario == null)
            {
                return NotFound(new
                {
                    mensaje = "Usuario no encontrado."
                });
            }

            if (!usuario.Activo)
            {
                return NoContent();
            }

            usuario.Activo = false;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // Convertir Usuario a UsuarioRespuestaDto
        private static UsuarioRespuestaDto MapearUsuario(Usuario usuario)
        {
            return new UsuarioRespuestaDto
            {
                IdUsuario = usuario.IdUsuario,
                Nombre = usuario.Nombre,
                Correo = usuario.Correo,
                Rol = usuario.Rol,
                Activo = usuario.Activo
            };
        }

        // Detectar duplicados de correo en SQL Server
        private static bool EsDuplicado(DbUpdateException ex)
        {
            var sqlException = ex.GetBaseException() as SqlException;

            return sqlException != null &&
                   (sqlException.Number == 2601 ||
                    sqlException.Number == 2627);
        }
    }
}