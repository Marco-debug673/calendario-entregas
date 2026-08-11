using Microsoft.EntityFrameworkCore;
using ToyotaUnidadesNuevasVentas.Data;
using ToyotaUnidadesNuevasVentas.Services;

DotNetEnv.Env.Load(); // Carga las variables de entorno desde el archivo .env

var builder = WebApplication.CreateBuilder(args);

// 1. Obtener la cadena de conexión desde appsettings.json
var connectionString = builder.Configuration.GetConnectionString("ConexionSQL");

// 2. Registrar el DbContext como un servicio, pasándole la cadena de conexión.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// Add services to the container.
builder.Services.AddControllersWithViews();

// Registrar la configuración SMTP
builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("SmtpSettings"));

// Registrar el servicio de correo electrónico
builder.Services.AddTransient<IEmailService, EmailService>();

// --- 1. Añadir servicios de sesión ---
builder.Services.AddDistributedMemoryCache(); // Almacenamiento en memoria para la sesión
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30); // La sesión expira después de 30 minutos de inactividad
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // Asegúrate de que esta línea esté presente
app.UseRouting();

app.UseAuthorization();

// --- 2. Habilitar el middleware de sesión ---
app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Index}/{action=Index}/{id?}");

app.Run();
