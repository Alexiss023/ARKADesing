namespace ARKADesingAPI.DTOs
{
    public class LoginResponseDto
    {
        public string AccessToken { get; set; } = "";

        public string TokenType { get; set; } = "Bearer";

        public DateTime ExpiresAtUtc { get; set; }

        public string Nombre { get; set; } = "";

        public string Correo { get; set; } = "";

        public string Rol { get; set; } = "";
    }
}