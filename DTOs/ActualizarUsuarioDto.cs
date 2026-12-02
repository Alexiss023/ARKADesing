using System.ComponentModel.DataAnnotations;

namespace ARKADesingAPI.DTOs
{
    public class ActualizarUsuarioDto
    {
        [Required]
        [StringLength(100)]
        public string Nombre { get; set; } = "";

        [Required]
        [EmailAddress]
        [StringLength(100)]
        public string Correo { get; set; } = "";

        [Required]
        [StringLength(20)]
        public string Rol { get; set; } = "";
    }
}