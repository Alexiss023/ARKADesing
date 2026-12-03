namespace ARKADesingAPI.DTOs
{
    public class PedidoCreateDTO
    {
        public int IdCliente { get; set; }
        public int IdUsuario { get; set; }
        public int? IdCotizacion { get; set; }
        public DateOnly? FechaEntregaEstimada { get; set; }
        public string? ObservacionInicial { get; set; }
        public List<DetallePedidoCreateDTO> Detalles { get; set; } = new List<DetallePedidoCreateDTO>();
    }

    public class DetallePedidoCreateDTO
    {
        public int IdProducto { get; set; }
        public int Cantidad { get; set; }
        public string? NotaPersonalizacion { get; set; }
    }

    public class PedidoDesdeCotizacionDTO
    {
        public int IdUsuario { get; set; }
        public DateOnly? FechaEntregaEstimada { get; set; }
        public string? Observacion { get; set; }
    }

    public class PagoCreateDTO
    {
        public decimal Monto { get; set; }
        public string Metodo { get; set; } = "Efectivo";
        public string? Referencia { get; set; }
    }

    public class EntregaUpsertDTO
    {
        public string Tipo { get; set; } = "Local"; // Ej: Local, Domicilio, Envio
        public string? Direccion { get; set; }
        public DateOnly? Fecha { get; set; }
        public string Estado { get; set; } = "Programada"; // Ej: Programada, En Camino, Entregado
        public int IdUsuario { get; set; }
    }

    public class CambioEstadoPedidoDTO
    {
        public int IdUsuario { get; set; }
        public string NuevoEstado { get; set; } = null!;
        public string? Observacion { get; set; }
    }
}