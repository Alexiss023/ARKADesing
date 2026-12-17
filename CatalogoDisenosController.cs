
using ARKADesingAPI.DTOs;
using ARKADesingAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ARKADesingAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class CatalogoDisenosController : ControllerBase
{
    private readonly ArkaDbContext _context;
    private readonly IWebHostEnvironment _environment;

    private static readonly string[] ExtensionesPermitidas =
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    public CatalogoDisenosController(
        ArkaDbContext context,
        IWebHostEnvironment environment)
    {
        _context = context;
        _environment = environment;
    }

    // GET: api/CatalogoDisenos
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> ObtenerDisenos(
        [FromQuery] int? idCategoria)
    {
        var consulta = _context.DisenosCatalogo
            .AsNoTracking()
            .Where(d => d.Activo);

        if (idCategoria.HasValue)
        {
            consulta = consulta.Where(
                d => d.IdCategoria == idCategoria.Value);
        }

        var disenos = await consulta
            .Select(d => new
            {
                d.IdDisenoCatalogo,
                d.Nombre,
                d.Descripcion,
                d.Precio,
                d.UnidadVenta,
                d.IdCategoria,
                Categoria = d.IdCategoriaNavigation.Nombre,
                d.ArchivoUrl,
                d.Activo
            })
            .ToListAsync();

        return Ok(disenos);
    }

    // GET: api/CatalogoDisenos/5
    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> ObtenerDiseno(int id)
    {
        var diseno = await _context.DisenosCatalogo
            .AsNoTracking()
            .Where(d => d.IdDisenoCatalogo == id && d.Activo)
            .Select(d => new
            {
                d.IdDisenoCatalogo,
                d.Nombre,
                d.Descripcion,
                d.Precio,
                d.UnidadVenta,
                d.IdCategoria,
                Categoria = d.IdCategoriaNavigation.Nombre,
                d.ArchivoUrl
            })
            .FirstOrDefaultAsync();

        if (diseno == null)
            return NotFound("No se encontró el diseño.");

        return Ok(diseno);
    }

    // POST: api/CatalogoDisenos
    [HttpPost]
    [Authorize(Roles = "administrador,diseñador")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> CrearDiseno(
        [FromForm] CrearDisenoCatalogoDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var categoriaExiste = await _context.Categoria
            .AnyAsync(c => c.IdCategoria == dto.IdCategoria);

        if (!categoriaExiste)
            return BadRequest("La categoría seleccionada no existe.");

        if (dto.Archivo == null || dto.Archivo.Length == 0)
            return BadRequest("Debe seleccionar una imagen.");

        var validacionImagen = ValidarImagen(dto.Archivo);

        if (validacionImagen != null)
            return BadRequest(validacionImagen);

        var rutaImagen = await GuardarImagen(dto.Archivo);

        var diseno = new DisenoCatalogo
        {
            Nombre = dto.Nombre.Trim(),
            Descripcion = dto.Descripcion?.Trim(),
            Precio = dto.Precio,
            UnidadVenta = NormalizarUnidad(dto.UnidadVenta),
            IdCategoria = dto.IdCategoria,
            ArchivoUrl = rutaImagen,
            Activo = true
        };

        _context.DisenosCatalogo.Add(diseno);

        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(ObtenerDiseno),
            new { id = diseno.IdDisenoCatalogo },
            new
            {
                mensaje = "Diseño creado correctamente.",
                diseno.IdDisenoCatalogo,
                diseno.Nombre,
                diseno.Descripcion,
                diseno.Precio,
                diseno.UnidadVenta,
                diseno.IdCategoria,
                diseno.ArchivoUrl
            });
    }

    // PUT: api/CatalogoDisenos/5
    [HttpPut("{id}")]
    [Authorize(Roles = "administrador,diseñador")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> ActualizarDiseno(
        int id,
        [FromForm] ActualizarDisenoCatalogoDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var diseno = await _context.DisenosCatalogo
            .FirstOrDefaultAsync(d => d.IdDisenoCatalogo == id);

        if (diseno == null)
            return NotFound("No se encontró el diseño.");

        var categoriaExiste = await _context.Categoria
            .AnyAsync(c => c.IdCategoria == dto.IdCategoria);

        if (!categoriaExiste)
            return BadRequest("La categoría seleccionada no existe.");

        if (dto.Archivo != null && dto.Archivo.Length > 0)
        {
            var validacionImagen = ValidarImagen(dto.Archivo);

            if (validacionImagen != null)
                return BadRequest(validacionImagen);

            EliminarImagenAnterior(diseno.ArchivoUrl);

            diseno.ArchivoUrl = await GuardarImagen(dto.Archivo);
        }

        diseno.Nombre = dto.Nombre.Trim();
        diseno.Descripcion = dto.Descripcion?.Trim();
        diseno.Precio = dto.Precio;
        diseno.UnidadVenta = NormalizarUnidad(dto.UnidadVenta);
        diseno.IdCategoria = dto.IdCategoria;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            mensaje = "Diseño actualizado correctamente.",
            diseno.IdDisenoCatalogo,
            diseno.Nombre,
            diseno.Descripcion,
            diseno.Precio,
            diseno.UnidadVenta,
            diseno.IdCategoria,
            diseno.ArchivoUrl
        });
    }

    // DELETE: api/CatalogoDisenos/5
    [HttpDelete("{id}")]
    [Authorize(Roles = "administrador,diseñador")]
    public async Task<IActionResult> EliminarDiseno(int id)
    {
        var diseno = await _context.DisenosCatalogo
            .FirstOrDefaultAsync(d => d.IdDisenoCatalogo == id);

        if (diseno == null)
            return NotFound("No se encontró el diseño.");

        // Eliminación lógica
        diseno.Activo = false;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            mensaje = "Diseño eliminado correctamente."
        });
    }

    // Convierte los valores vacíos en NULL.
    // La unidad de venta es opcional.
    private static string? NormalizarUnidad(string? unidad)
    {
        return string.IsNullOrWhiteSpace(unidad)
            ? null
            : unidad.Trim();
    }

    // Validar imagen
    private static string? ValidarImagen(IFormFile archivo)
    {
        if (archivo.Length > 5 * 1024 * 1024)
            return "La imagen no puede superar los 5 MB.";

        var extension = Path.GetExtension(archivo.FileName)
            .ToLowerInvariant();

        if (!ExtensionesPermitidas.Contains(extension))
            return "Formato no permitido. Use JPG, JPEG, PNG o WEBP.";

        return null;
    }

    // Guardar imagen
    private async Task<string> GuardarImagen(IFormFile archivo)
    {
        var carpeta = Path.Combine(
            _environment.WebRootPath,
            "imagenes",
            "disenos");

        Directory.CreateDirectory(carpeta);

        var extension = Path.GetExtension(archivo.FileName)
            .ToLowerInvariant();

        var nombreArchivo = $"{Guid.NewGuid()}{extension}";

        var rutaCompleta = Path.Combine(carpeta, nombreArchivo);

        using (var stream = new FileStream(
            rutaCompleta,
            FileMode.Create))
        {
            await archivo.CopyToAsync(stream);
        }

        return $"/imagenes/disenos/{nombreArchivo}";
    }

    // Eliminar imagen anterior
    private void EliminarImagenAnterior(string? archivoUrl)
    {
        if (string.IsNullOrWhiteSpace(archivoUrl))
            return;

        var nombreArchivo = Path.GetFileName(archivoUrl);

        var ruta = Path.Combine(
            _environment.WebRootPath,
            "imagenes",
            "disenos",
            nombreArchivo);

        if (System.IO.File.Exists(ruta))
            System.IO.File.Delete(ruta);
    }
}
