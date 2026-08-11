// Models/Notificacion.cs (Nuevo archivo)
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ToyotaUnidadesNuevasVentas.Models
{
    [Table("notificaciones")]
    public class Notificacion
    {
        [Key]
        public int id_notificacion { get; set; }
        public string? mensaje { get; set; }
        public int id_usuario { get; set; }
        public bool leida { get; set; } = false;
        public DateTime fecha_creacion { get; set; } = DateTime.Now;
        // Clave foránea para enlazar con el usuario
        [ForeignKey("id_usuario")]
        public virtual Usuario id_usuario_fk { get; set; }
    }
}