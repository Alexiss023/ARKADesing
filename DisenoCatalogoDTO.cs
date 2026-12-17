
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace ARKADesingAPI.DTOs;

public class CrearDisenoCatalogoDto
{
    [Required]
    [StringLength(100)]
    public string Nombre { get; set; } = null!;

    [StringLength(255)]
    public string? Descripcion { get; set; }

    [Required]
    public int IdCategoria { get; set; }

    [Required]
    [Range(typeof(decimal), "0.01", "999999.99")]
    public decimal Precio { get; set; }

    [StringLength(30)]
    public string? UnidadVenta { get; set; }

    [Required]
    public IFormFile Archivo { get; set; } = null!;
}
