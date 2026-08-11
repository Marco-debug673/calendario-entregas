using System;

namespace ToyotaUnidadesNuevasVentas.ViewModels
{
    public class CitaEntregaViewModel
    {
        public int IdDetalleUnidad { get; set; }
        public string Vendedor { get; set; }
        public string Nomenclatura { get; set; }
        public string Cliente { get; set; }
        public DateOnly Fecha { get; set; }
        public TimeOnly Hora { get; set; }
        public string Codigo { get; set; }
        public string Modelo { get; set; }
        public string VIN { get; set; }
        public int Sala { get; set; }
    }
}