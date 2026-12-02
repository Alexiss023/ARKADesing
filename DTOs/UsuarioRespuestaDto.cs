namespace ARKADesingAPI.DTOs
{
    public class UsuarioRespuestaDto
    {
        public int IdUsuario { get; set; }

        public string Nombre { get; set; } = "";

        public string Correo { get; set; } = "";

        public string Rol { get; set; } = "";

        public bool Activo { get; set; }
    }
}