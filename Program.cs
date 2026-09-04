using Microsoft.EntityFrameworkCore;
using ToyotaUnidadesNuevasVentas.Data;
using ToyotaUnidadesNuevasVentas.Services;

DotNetEnv.Env.Load(); // Carga las variables de entorno desde el archivo .env

var builder = WebApplication.CreateBuilder(args);

// 1. Obtener la cadena de conexión (intenta appsettings y luego Variable de Entorno)
var connectionString = builder.Configuration.GetConnectionString("ConexionSQL") 
                       ?? Environment.GetEnvironmentVariable("ConexionSQL");

// Validación explícita
if (string.IsNullOrEmpty(connectionString))
{
    throw new InvalidOperationException("CRÍTICO: No se encontró la cadena de conexión 'ConexionSQL' ni en appsettings ni en variables de entorno.");
}

// 2. Registrar el DbContext con la cadena de conexión validada
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// Add services to the container.
builder.Services.AddControllersWithViews();

// Registrar la configuración SMTP
builder.Configuration.GetSection("SmtpSettings")["Password"] = Environment.GetEnvironmentVariable("SmtpSettings__Password");
builder.Services.Configure<SmtpSettings>(options => 
{
    builder.Configuration.GetSection("SmtpSettings").Bind(options);
    // Sobrescribimos el puerto y habilitamos SSL para que funcione con smtp.live.com
    options.Port = 587;
});

// Registrar el servicio de correo electrónico
builder.Services.AddTransient<IEmailService, EmailService>();

// --- Añadir servicios de sesión ---
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthorization();

// --- Habilitar el middleware de sesión ---
app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Index}/{action=Index}/{id?}");

app.Run();