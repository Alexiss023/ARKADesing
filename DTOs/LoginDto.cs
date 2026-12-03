using System.ComponentModel.DataAnnotations;

namespace ARKADesingAPI.DTOs
{
    public class LoginDto
    {
        [Required]
        [EmailAddress]
        public string Correo { get; set; } = "";

        [Required]
        public string Contrasena { get; set; } = "";
    }
}