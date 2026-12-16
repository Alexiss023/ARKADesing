using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ARKADesingAPI.Models
{
    [Table("Factura")]
    public class Factura
    {
        [Key]
        [Column("id_factura")]
        public int IdFactura { get; set; }

        [Column("id_pedido")]
        public int IdPedido { get; set; }

        [Column("numero_factura")]
        public string NumeroFactura { get; set; } = string.Empty;

        [Column("cai")]
        public string Cai { get; set; } = string.Empty;

        [Column("rtn_cliente")]
        public string? RtnCliente { get; set; }

        [Column("nombre_cliente")]
        public string NombreCliente { get; set; } = string.Empty;

        [Column("fecha_emision")]
        public DateTime FechaEmision { get; set; } = DateTime.Now;

        [Column("subtotal", TypeName = "decimal(12,2)")]
        public decimal Subtotal { get; set; }

        [Column("isv", TypeName = "decimal(12,2)")]
        public decimal Isv { get; set; }

        [Column("total", TypeName = "decimal(12,2)")]
        public decimal Total { get; set; }

        [Column("estado")]
        public string Estado { get; set; } = "emitida";

        [ForeignKey("IdPedido")]
        public virtual Pedido? IdPedidoNavigation { get; set; }
    }
}
