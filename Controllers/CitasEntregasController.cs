using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToyotaUnidadesNuevasVentas.Data;
using ToyotaUnidadesNuevasVentas.ViewModels;
using ToyotaUnidadesNuevasVentas.Models;
using System.Linq;
using System.Threading.Tasks;
using System;
using ToyotaUnidadesNuevasVentas.Services;

namespace ToyotaUnidadesNuevasVentas.Controllers
{
    public class CitasEntregasController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;

        public CitasEntregasController(ApplicationDbContext context, IEmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        // GET: /CitasEntregas/Index
        // Muestra una tabla con todas las citas de entregas programadas.
        public async Task<IActionResult> Index()
        {
            var nombreUsuario = HttpContext.Session.GetString("NombreUsuario");
            var query = _context.Detalle_Unidades_Nuevas.AsQueryable();

            if (nombreUsuario == "jefe102" || nombreUsuario == "analista106")
            {
                // --- INICIO: Excluir citas canceladas de la tabla de acciones ---
                const string idMarkerCancelada = "Cita Cancelada ID:";
                var idsCitasCanceladas = await _context.Notificaciones
                    .Where(n => n.mensaje.StartsWith(idMarkerCancelada))
                    .Select(n => n.mensaje)
                    .ToListAsync();

                var idsCanceladasInt = idsCitasCanceladas.Select(msg =>
                {
                    var idStr = msg.Split(':')[1]; // "Cita Cancelada ID:123:motivo" -> "123"
                    return int.TryParse(idStr, out int id) ? id : -1;
                }).ToHashSet();

                // Aplicamos el filtro para que las citas canceladas no aparezcan en la tabla.
                query = query.Where(d => !idsCanceladasInt.Contains(d.id_detalle_unidades));
                // --- FIN: Excluir citas canceladas ---

                // Obtenemos los IDs de todas las citas que ya han sido aprobadas (tienen una notificación)
                const string idMarker = "Cita Aprobada ID:";
                var idsCitasAprobadas = await _context.Notificaciones
                    .Where(n => n.mensaje.Contains(idMarker)) // Filtramos solo notificaciones de aprobación
                    .Select(n => n.mensaje)
                    .ToListAsync();

                // Convertimos los IDs de string a int
                var idsAprobadasInt = idsCitasAprobadas.Select(msg =>
                {
                    var markerIndex = msg.IndexOf(idMarker);
                    if (markerIndex == -1) return -1; // Si no encuentra el marcador, devuelve -1

                    var idStr = msg.Substring(markerIndex + idMarker.Length).Trim();
                    return int.TryParse(idStr, out int id) ? id : -1;
                }).ToHashSet();

                // Obtenemos los IDs de las citas que ya han sido confirmadas por el analista
                const string idMarkerConfirmada = "Cita Confirmada ID:";
                var idsCitasConfirmadas = await _context.Notificaciones
                    .Where(n => n.mensaje.Contains(idMarkerConfirmada))
                    .Select(n => int.Parse(n.mensaje.Substring(idMarkerConfirmada.Length)))
                    .ToHashSetAsync();

                if (nombreUsuario == "jefe102")
                {
                    // El jefe ve las citas cuyo ID NO está en la lista de aprobadas.
                    query = query.Where(d => !idsAprobadasInt.Contains(d.id_detalle_unidades));
                }
                else // nombreUsuario == "analista106"
                {
                    // El analista ve las citas aprobadas que AÚN NO han sido confirmadas por él.
                    query = query.Where(d => idsAprobadasInt.Contains(d.id_detalle_unidades) && !idsCitasConfirmadas.Contains(d.id_detalle_unidades));
                }
            }

            var citas = await query
                .Include(d => d.Unidades_Nuevas)
                .Include(d => d.Clientes)
                .Include(d => d.Usuario)
                .OrderBy(d => d.Unidades_Nuevas.fecha).ThenBy(d => d.Unidades_Nuevas.hora)
                .Select(d => new CitaEntregaViewModel
                {
                    IdDetalleUnidad = d.id_detalle_unidades,
                    Vendedor = $"{d.Usuario.nombre} {d.Usuario.apellido_paterno} {d.Usuario.apellido_materno}".Trim(),
                    Nomenclatura = d.Usuario.nombre_usuario,
                    Cliente = $"{d.Clientes.nombre} {d.Clientes.apellido_paterno} {d.Clientes.apellido_materno}".Trim(),
                    Fecha = d.Unidades_Nuevas.fecha,
                    Hora = d.Unidades_Nuevas.hora,
                    Codigo = d.Unidades_Nuevas.codigo.ToString(),
                    Modelo = d.Unidades_Nuevas.modelo_unidad,
                    VIN = d.Unidades_Nuevas.vin,
                    Sala = d.Unidades_Nuevas.sala
                })
                .ToListAsync();

            return View("~/Views/Home/citas_entregas.cshtml", citas);
        }

        // POST: /CitasEntregas/AprobarCita/{id}
        // Crea una notificación para el analista cuando el jefe aprueba una cita.
        [HttpPost]
        public async Task<IActionResult> AprobarCita(int id)
        {
            // --- INICIO: Obtener el usuario que está aprobando (jefe102) ---
            var idUsuarioAprobador = HttpContext.Session.GetInt32("UsuarioId");
            if (idUsuarioAprobador == null)
            {
                return Unauthorized(new { success = false, message = "Su sesión ha expirado. Por favor, inicie sesión de nuevo." });
            }
            var usuarioAprobador = await _context.Usuarios.FindAsync(idUsuarioAprobador.Value);
            if (usuarioAprobador == null)
            {
                return NotFound(new { success = false, message = "No se pudo encontrar al usuario que está realizando la aprobación." });
            }
            // --- FIN: Obtener el usuario que está aprobando ---

            // 1. Buscar al usuario 'analista106' para obtener su ID
            var analista = await _context.Usuarios.FirstOrDefaultAsync(u => u.nombre_usuario == "analista106");
            if (analista == null)
            {
                return NotFound(new { success = false, message = "El usuario 'analista106' no fue encontrado." });
            }

            // 2. Obtener datos de la cita para un mensaje más detallado
            var cita = await _context.Detalle_Unidades_Nuevas
                .Include(d => d.Clientes)
                .Include(d => d.Unidades_Nuevas)
                .Include(d => d.Usuario)
                .FirstOrDefaultAsync(d => d.id_detalle_unidades == id);

            if (cita == null)
            {
                return NotFound(new { success = false, message = "La cita no fue encontrada." });
            }

            // 3. Crear la notificación
            var notificacion = new Notificacion
            {
                // Mensaje para el usuario (toast)
                mensaje = $"Cita aprobada para cliente: {cita.Clientes.nombre} {cita.Clientes.apellido_paterno} {cita.Clientes.apellido_materno}. Cita Aprobada ID: {cita.id_detalle_unidades}",
                id_usuario = analista.id_usuario, // ID del analista
                leida = false,
                fecha_creacion = DateTime.Now
            };
            _context.Notificaciones.Add(notificacion);
            await _context.SaveChangesAsync();

            // 4. Enviar correo electrónico al analista (si tiene uno configurado)
            if (!string.IsNullOrEmpty(analista.correo_electronico))
            {
                var subject = $"Una cita de entrega ha sido aprobada - Folio #{cita.id_detalle_unidades}";
                var body = $@"
                    <h3>Cita de Entrega Aprobada para Confirmación</h3>
                    <p>El usuario de <strong>Administración:</strong> {usuarioAprobador.nombre} {usuarioAprobador.apellido_paterno} {usuarioAprobador.apellido_materno}
                    con nomenclatura: <strong>{usuarioAprobador.nombre_usuario}</strong>
                    ha aprobado la siguiente cita y requiere tu confirmación para la entrega de la unidad.</p>
                    <hr>
                    <p><strong>Folio:</strong> #{cita.id_detalle_unidades}</p>
                    <p><strong>Cliente:</strong> {cita.Clientes.nombre} {cita.Clientes.apellido_paterno} {cita.Clientes.apellido_materno}</p>
                    <p><strong>Fecha:</strong> {cita.Unidades_Nuevas.fecha:dd/MM/yyyy}</p>
                    <p><strong>Hora:</strong> {cita.Unidades_Nuevas.hora:hh:mm}</p>
                    <p><strong>Unidad:</strong> {cita.Unidades_Nuevas.modelo_unidad}</p>
                    <p><strong>VIN:</strong> {cita.Unidades_Nuevas.vin}</p>
                    <p><strong>Sala de Entrega:</strong> {cita.Unidades_Nuevas.sala}</p>
                    <p>Por favor, ingresa al sistema para confirmar y ver los detalles completos.</p>
                    <hr>
                    <p><em>Este es un correo generado automáticamente por el sistema de Entrega de Unidades Nuevas Toyota.</em></p>";

                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _emailService.SendEmailAsync(analista.correo_electronico, subject, body);
                    }
                    catch { }
                });
            }

            return Ok(new { success = true, message = "Notificación enviada al Coordinador VDQI." });
        }

        // POST: /CitasEntregas/RechazarCita/{id}
        // Crea una notificación para el vendedor original cuando el jefe rechaza una cita.
        [HttpPost]
        public async Task<IActionResult> RechazarCita(int id, [FromBody] ComentarioViewModel model)
        {
            // --- Validación de sesión y modelo ---
            var idUsuarioJefe = HttpContext.Session.GetInt32("UsuarioId");
            if (idUsuarioJefe == null)
            {
                return Unauthorized(new { success = false, message = "Su sesión ha expirado." });
            }
            if (model == null || string.IsNullOrWhiteSpace(model.Comentario))
            {
                return BadRequest(new { success = false, message = "El comentario no puede estar vacío." });
            }

            // --- Obtener la cita y el vendedor que la creó ---
            var cita = await _context.Detalle_Unidades_Nuevas
                .Include(d => d.Usuario) // Vendedor que creó la cita
                .Include(d => d.Clientes)
                .Include(d => d.Unidades_Nuevas)
                .FirstOrDefaultAsync(d => d.id_detalle_unidades == id);

            if (cita == null)
            {
                return NotFound(new { success = false, message = "La cita no fue encontrada." });
            }

            var vendedor = cita.Usuario;
            if (vendedor == null)
            {
                return NotFound(new { success = false, message = "No se pudo encontrar al vendedor que agendó esta cita." });
            }

            // --- Guardar el comentario en la tabla principal de la cita ---
            cita.comentarios = model.Comentario;
            _context.Detalle_Unidades_Nuevas.Update(cita);

            // --- Crear la notificación para el vendedor ---
            var notificacion = new Notificacion
            {
                mensaje = $"Cita no aprobada ID:{cita.id_detalle_unidades}: {model.Comentario}", // Incluimos el ID de la cita
                id_usuario = vendedor.id_usuario,
                leida = false,
                fecha_creacion = DateTime.Now
            };
            _context.Notificaciones.Add(notificacion);
            await _context.SaveChangesAsync();

            // --- Enviar correo electrónico al vendedor (si tiene uno) ---
            if (!string.IsNullOrEmpty(vendedor.correo_electronico))
            {
                var subject = $"Cita no aprobada - Folio #{cita.id_detalle_unidades}";
                var body = $@"
                    <h3>Cita de entrega del vehículo no aprobada</h3>
                    <p><strong>Folio:</strong> #{cita.id_detalle_unidades}</p>
                    <p>La cita de entrega con fecha {cita.Unidades_Nuevas.fecha:dd/MM/yyyy} y hora {cita.Unidades_Nuevas.hora:hh:mm}
                    para el cliente: <strong>{cita.Clientes.nombre} {cita.Clientes.apellido_paterno} {cita.Clientes.apellido_materno}</strong>
                    no ha sido aprobada por el siguiente motivo:</p>
                    <blockquote style='border-left: 4px solid #EB0A1E; padding-left: 15px; margin-left: 5px;'>
                        <p><em>""{model.Comentario}""</em></p>
                    </blockquote>
                    <p>Código: <strong>{cita.Unidades_Nuevas.codigo}</strong>, Unidad: <strong>{cita.Unidades_Nuevas.modelo_unidad}</strong></p>
                    <p>VIN: <strong>{cita.Unidades_Nuevas.vin}</strong> </p>
                    <p>Sala de Entrega: <strong>{cita.Unidades_Nuevas.sala}</strong> </p>
                    <p>Por favor, revisa la cita en el calendario para ver los detalles, realiza las correcciones necesarias y/o contacta a tu gerente.</p>
                    <hr>
                    <p><em>Este es un correo generado automáticamente por el sistema de Entrega de Unidades Nuevas Toyota.</em></p>";
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _emailService.SendEmailAsync(vendedor.correo_electronico, subject, body);
                    }
                    catch { }
                });
            }

            return Ok(new { success = true, message = "Notificación de rechazo enviada al vendedor." });
        }

        // POST: /CitasEntregas/ReenviarParaAprobacion/{id}
        // Permite al vendedor reenviar una cita previamente rechazada para una nueva aprobación.
        [HttpPost]
        public async Task<IActionResult> ReenviarParaAprobacion(int id)
        {
            // --- Validación de sesión ---
            var idVendedor = HttpContext.Session.GetInt32("UsuarioId");
            if (idVendedor == null)
            {
                return Unauthorized(new { success = false, message = "Su sesión ha expirado." });
            }

            // --- Obtener datos de la cita, vendedor y jefe ---
            var cita = await _context.Detalle_Unidades_Nuevas
                .Include(d => d.Usuario)
                .Include(d => d.Clientes)
                .FirstOrDefaultAsync(d => d.id_detalle_unidades == id);

            var vendedor = await _context.Usuarios.FindAsync(idVendedor.Value);
            var jefe = await _context.Usuarios.FirstOrDefaultAsync(u => u.nombre_usuario == "jefe102");

            if (cita == null || vendedor == null || jefe == null)
            {
                return NotFound(new { success = false, message = "No se pudieron encontrar los datos necesarios para reenviar la cita." });
            }

            // --- Eliminar notificaciones de estado anteriores para limpiar el flujo ---
            // 1. Eliminar la notificación de RECHAZO.
            var notificacionRechazo = await _context.Notificaciones
                .FirstOrDefaultAsync(n => n.id_usuario == idVendedor.Value && n.mensaje.StartsWith($"Cita no aprobada ID:{id}:"));

            if (notificacionRechazo != null)
            {
                _context.Notificaciones.Remove(notificacionRechazo);
            }

            // 2. Eliminar la notificación de APROBACIÓN anterior (si existiera, para evitar inconsistencias).
            var notificacionAprobacionPrevia = await _context.Notificaciones
                .FirstOrDefaultAsync(n => n.mensaje.EndsWith($"Cita Aprobada ID: {id}"));
            if (notificacionAprobacionPrevia != null)
            {
                _context.Notificaciones.Remove(notificacionAprobacionPrevia);
            }

            // --- Crear nueva notificación para el jefe ---
            var mensajeNotificacion = $"{vendedor.nombre} {vendedor.apellido_paterno} {vendedor.apellido_materno} ha corregido y reenviado una cita para aprobación.";
            var nuevaNotificacion = new Notificacion
            {
                mensaje = mensajeNotificacion,
                id_usuario = jefe.id_usuario,
                leida = false,
                fecha_creacion = DateTime.Now
            };
            _context.Notificaciones.Add(nuevaNotificacion);
            await _context.SaveChangesAsync();

            // --- Enviar correo al jefe ---
            if (!string.IsNullOrEmpty(jefe.correo_electronico))
            {
                var subject = "Cita de Entrega Reenviada para Aprobación";
                var body = $@"
                    <h3>Cita Corregida para Aprobación</h3>
                    <p>El vendedor <strong>{vendedor.nombre} {vendedor.apellido_paterno} {vendedor.apellido_materno}</strong>
                    ha corregido y reenviado la cita para el cliente <strong>{cita.Clientes.nombre} {cita.Clientes.apellido_paterno}
                    {cita.Clientes.apellido_materno}</strong> con fecha: {cita.Unidades_Nuevas.fecha:dd/MM/yyyy} y hora: {cita.Unidades_Nuevas.hora:hh:mm}
                    para la unidad: <strong>{cita.Unidades_Nuevas.modelo_unidad}</strong> con código: <strong>{cita.Unidades_Nuevas.codigo},</strong>
                    VIN: <strong>{cita.Unidades_Nuevas.vin} </strong> y Sala de Entrega: <strong>{cita.Unidades_Nuevas.sala} </strong>.</p>
                    <p>Por favor, ingresa al sistema en la sección de 'Citas de Entregas' para revisarla y aprobarla.</p>
                    <hr>
                    <p><em>Este es un correo generado automáticamente por el sistema de Entrega de Unidades Nuevas Toyota.</em></p>";
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _emailService.SendEmailAsync(jefe.correo_electronico, subject, body);
                    }
                    catch { }
                });
            }

            return Ok(new { success = true, message = "La cita ha sido reenviada para su aprobación." });
        }

        // POST: /CitasEntregas/ConfirmarEntrega/{id}
        // El analista confirma la entrega, notificando al vendedor.
        [HttpPost]
        public async Task<IActionResult> ConfirmarEntrega(int id)
        {
            // 1. Validar que el usuario sea el analista
            var idAnalista = HttpContext.Session.GetInt32("UsuarioId");
            var nombreUsuarioAnalista = HttpContext.Session.GetString("NombreUsuario");

            if (idAnalista == null || nombreUsuarioAnalista != "analista106")
            {
                return Unauthorized(new { success = false, message = "No tiene permiso para realizar esta acción." });
            }

            var analista = await _context.Usuarios.FindAsync(idAnalista.Value);

            // 2. Obtener la cita y el vendedor original
            var cita = await _context.Detalle_Unidades_Nuevas
                .Include(d => d.Usuario) // Vendedor
                .Include(d => d.Clientes)
                .Include(d => d.Unidades_Nuevas)
                .FirstOrDefaultAsync(d => d.id_detalle_unidades == id);

            if (cita == null || cita.Usuario == null)
            {
                return NotFound(new { success = false, message = "No se encontró la cita o el vendedor asociado." });
            }

            var vendedor = cita.Usuario;
            var jefe103 = await _context.Usuarios.FirstOrDefaultAsync(u => u.nombre_usuario == "jefe103");

            // 3. Crear notificación para el vendedor
            var mensajeNotificacionVendedor = $"La cita de entrega para el cliente: {cita.Clientes.nombre} {cita.Clientes.apellido_paterno} {cita.Clientes.apellido_materno} ha sido confirmada por el Coordinador VDQI.";
            var notificacionVendedor = new Notificacion
            {
                mensaje = mensajeNotificacionVendedor,
                id_usuario = vendedor.id_usuario,
                leida = false,
                fecha_creacion = DateTime.Now
            };
            _context.Notificaciones.Add(notificacionVendedor);

            // 4. Crear una notificación "marcador" para saber que ya fue confirmada
            var notificacionMarcador = new Notificacion
            {
                mensaje = $"Cita Confirmada ID:{cita.id_detalle_unidades}",
                id_usuario = analista.id_usuario, // Asociada al analista
                leida = true, // No necesita ser vista
                fecha_creacion = DateTime.Now
            };
            _context.Notificaciones.Add(notificacionMarcador);

            await _context.SaveChangesAsync();

            // 5. Enviar correo al vendedor y al jefe103
            var subject = $"¡Cita de Entrega Confirmada! - Folio #{cita.id_detalle_unidades}";
            var body = $@"
                <h3>Cita de Entrega Confirmada</h3>
                <p>¡Buenas noticias! La cita de entrega para el cliente: <strong>{cita.Clientes.nombre}
                {cita.Clientes.apellido_paterno} {cita.Clientes.apellido_materno}</strong> ha sido
                confirmada por el usuario: {analista.nombre} {analista.apellido_paterno}
                {analista.apellido_materno} con nomenclatura: {analista.nombre_usuario}.</p>
                <hr>
                <p><strong>Folio:</strong> #{cita.id_detalle_unidades}</p>
                <p><strong>Fecha:</strong> {cita.Unidades_Nuevas.fecha:dd/MM/yyyy}</p>
                <p><strong>Hora:</strong> {cita.Unidades_Nuevas.hora:hh:mm}</p>
                <p><strong>Unidad:</strong> {cita.Unidades_Nuevas.modelo_unidad}</p>
                <p><strong>Código:</strong> {cita.Unidades_Nuevas.codigo}</p>
                <p><strong>VIN:</strong> {cita.Unidades_Nuevas.vin}</p>
                <p><strong>Sala de Entrega:</strong> {cita.Unidades_Nuevas.sala}</p>
                <hr>
                <p>Todo está listo para la entrega. Por favor, asegúrate de que el cliente esté informado.</p>
                <p><em>Este es un correo generado automáticamente por el sistema de Entrega de Unidades Nuevas Toyota.</em></p>";
            _ = Task.Run(async () =>
            {
                if (!string.IsNullOrEmpty(vendedor.correo_electronico))
                {
                    try
                    {
                        await _emailService.SendEmailAsync(vendedor.correo_electronico, subject, body);
                    }
                    catch { }
                }

                if (jefe103 != null && !string.IsNullOrEmpty(jefe103.correo_electronico))
                {
                    try
                    {
                        await _emailService.SendEmailAsync(jefe103.correo_electronico, subject, body);
                    }
                    catch { }
                }
            });

            return Ok(new { success = true, message = "Cita confirmada. Se ha notificado al vendedor." });
        }
    }
}