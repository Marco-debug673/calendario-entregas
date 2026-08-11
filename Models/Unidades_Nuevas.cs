using System.ComponentModel.DataAnnotations;

namespace ToyotaUnidadesNuevasVentas.Models
{
    public class Unidades_Nuevas
    {
        [Key]
        public int id_unidad {get; set;}
        public DateOnly fecha {get; set;}
        public TimeOnly hora {get; set;}
        public string? vin {get; set;}
        public int codigo {get; set;}
        public string? modelo_unidad {get; set;}
        public byte sala {get; set;}
    }
}