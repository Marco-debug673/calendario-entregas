using System.ComponentModel.DataAnnotations;

namespace ToyotaUnidadesNuevasVentas.Models
{
    public class Usuario
    {
        [Key]
        public int id_usuario {get; set;}
        public string? nombre {get; set;}
        public string? apellido_paterno {get; set;}
        public string? apellido_materno {get; set;}
        public string? nombre_usuario {get; set;}
        public string? contrasena {get; set;}
        public string? correo_electronico {get; set;}
    }
}