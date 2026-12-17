
using System;
using System.ComponentModel.DataAnnotations;

namespace ARKADesingAPI.Models;

public partial class DisenoCatalogo
{
    public int IdDisenoCatalogo { get; set; }

    public int IdCategoria { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public decimal Precio { get; set; }

    [StringLength(30)]
    public string? UnidadVenta { get; set; }

    public string ArchivoUrl { get; set; } = null!;

    public bool Activo { get; set; } = true;

    public virtual Categorium IdCategoriaNavigation { get; set; } = null!;
}
