namespace ARKADesingAPI.DTOs
{
    public class CotizacionCreateDTO
    {
        public int IdCliente { get; set; }
        public int IdUsuario { get; set; }
        public DateOnly Vigencia { get; set; }
        public string? DescripcionTrabajo { get; set; }
        public string Estado { get; set; } = "Pendiente";
        public List<DetalleCotizacionCreateDTO> Detalles { get; set; } = new List<DetalleCotizacionCreateDTO>();
    }

    public class DetalleCotizacionCreateDTO
    {
        public int IdProducto { get; set; }
        public int Cantidad { get; set; }
        public string? NotaPersonalizacion { get; set; }
    }
}
