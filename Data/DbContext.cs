using Microsoft.EntityFrameworkCore;
using ToyotaUnidadesNuevasVentas.Models;

namespace ToyotaUnidadesNuevasVentas.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        // DbSet para cada una de tus tablas. Esto permite consultarlas.
        public DbSet<Clientes> Clientes { get; set; }
        public DbSet<Usuario> Usuarios { get; set; }
        public DbSet<Unidades_Nuevas> Unidades_Nuevas { get; set; }
        public DbSet<Detalle_Unidades_Nuevas> Detalle_Unidades_Nuevas { get; set; }
        public DbSet<Notificacion> Notificaciones { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // --- Mapeo explícito de nombres de tablas ---
            // Le decimos a EF Core el nombre exacto de cada tabla en la base de datos,
            // ya que por defecto buscaría nombres en PascalCase (ej. "Clientes" en vez de "clientes").
            modelBuilder.Entity<Usuario>().ToTable("usuarios");
            modelBuilder.Entity<Clientes>().ToTable("clientes");
            modelBuilder.Entity<Unidades_Nuevas>().ToTable("unidades_nuevas");
            modelBuilder.Entity<Detalle_Unidades_Nuevas>().ToTable("detalle_unidades_nuevas");
            modelBuilder.Entity<Notificacion>().ToTable("notificaciones");
        }
    }
}