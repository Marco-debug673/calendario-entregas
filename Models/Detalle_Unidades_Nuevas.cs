using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ToyotaUnidadesNuevasVentas.Models
{
    public class Detalle_Unidades_Nuevas
    {
        [Key]
        public int id_detalle_unidades {get; set;}
        public string? comentarios {get; set;}

        // --- Llaves Foráneas ---
        [ForeignKey("Unidades_Nuevas")]
        public int id_unidad { get; set; }
        [ForeignKey("Usuario")]
        public int id_usuario { get; set; }
        [ForeignKey("Clientes")]
        public int id_cliente { get; set; }

        // Estas propiedades le dicen a EF Core cómo están relacionadas las tablas.
        public virtual Unidades_Nuevas? Unidades_Nuevas { get; set; }
        public virtual Usuario? Usuario { get; set; }
        public virtual Clientes? Clientes { get; set; }
    }
}