using System.ComponentModel.DataAnnotations;

namespace ToyotaUnidadesNuevasVentas.Models
{
    public class Clientes
    {
        [Key]
        public int id_cliente {get; set;}
        public string? nombre {get; set;}
        public string? apellido_paterno {get; set;}
        public string? apellido_materno {get; set;}
    }
}