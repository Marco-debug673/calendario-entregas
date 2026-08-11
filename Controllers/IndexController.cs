using Microsoft.AspNetCore.Mvc;
using ToyotaUnidadesNuevasVentas.Data;
using System.Linq;
using Microsoft.EntityFrameworkCore; // 1. Añadir esta directiva para usar FirstOrDefaultAsync
using System.Threading.Tasks;


namespace ToyotaUnidadesNuevasVentas.Controllers
{
    public class IndexController : Controller
    {
        private readonly ApplicationDbContext _context;

        // Inyectamos el DbContext para poder usar la base de datos
        public IndexController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Index/
        // Esta acción muestra la página de inicio de sesión
        [HttpGet]
        public IActionResult Index()
        {
            // 2. Redirigir a la vista de login correcta si se accede directamente
            return View("~/Views/Home/Index.cshtml");
        }

        // POST: /Index/
        // Esta acción se ejecuta cuando el usuario envía el formulario
        [HttpPost]
        [ValidateAntiForgeryToken] // Ayuda a prevenir ataques CSRF
        public async Task<IActionResult> Index(string username, string password)
        {
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                ViewData["ErrorMessage"] = "El usuario y la contraseña no pueden estar vacíos.";
                return View("~/Views/Home/Index.cshtml"); // 3. Devolver la vista correcta en caso de error
            }

            // Buscamos en la base de datos si existe un usuario con ese nombre de usuario y contraseña
            var cleanUsername = username.Trim();
            var cleanPassword = password.Trim();

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.nombre_usuario == cleanUsername && u.contrasena == cleanPassword);

            if (usuario != null)
            {
                // Si el usuario existe, lo redirigimos al calendario
                // --- Guardar datos del usuario en la sesión ---
                HttpContext.Session.SetInt32("UsuarioId", usuario.id_usuario);
                HttpContext.Session.SetString("NombreUsuario", usuario.nombre_usuario);
                HttpContext.Session.SetString("NombreCompleto", $"{usuario.nombre} {usuario.apellido_paterno} {usuario.apellido_materno}".Trim());
                // --- Fin de guardar datos ---

                return RedirectToAction("Index", "Calendario");
            }
            else
            {
                // Si no existe, mostramos un mensaje de error y volvemos a mostrar el formulario
                ViewData["ErrorMessage"] = "Usuario o contraseña incorrectos.";
                return View("~/Views/Home/Index.cshtml"); // 4. Devolver la vista correcta en caso de error
            }
        }

        // GET: /Index/Logout
        // Cierra la sesión del usuario y lo redirige a la página de login.
        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Index");
        }
    }
}