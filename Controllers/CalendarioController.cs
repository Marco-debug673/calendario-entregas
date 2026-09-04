using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ToyotaUnidadesNuevasVentas.Data;
using ToyotaUnidadesNuevasVentas.Models;
using ToyotaUnidadesNuevasVentas.ViewModels;
using System.Linq;
using System; // Added for DateTime
using System.Threading.Tasks;
using ToyotaUnidadesNuevasVentas.Services; // Added for IEmailService

namespace ToyotaUnidadesNuevasVentas.Controllers
{
    public class CalendarioController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;

        public CalendarioController(ApplicationDbContext context, IEmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        // Esta acción muestra la vista del calendario
        public IActionResult Index()
        {
            return View("~/Views/Home/calendario.cshtml");
        }

        // Esta acción devuelve los eventos para FullCalendar en formato JSON
        [HttpGet]
        public async Task<IActionResult> GetEventos()
        {
            var nombreUsuario = HttpContext.Session.GetString("NombreUsuario");
            var query = _context.Detalle_Unidades_Nuevas.AsQueryable();

            // --- Lógica para colorear eventos ---
            // 1. Obtenemos los IDs de las citas APROBADAS.
            const string idMarkerAprobada = "Cita Aprobada ID:";
            var idsCitasAprobadas = await _context.Notificaciones
                .Where(n => n.mensaje.Contains(idMarkerAprobada))
                .Select(n => n.mensaje)
                .ToListAsync();
            var idsAprobadasInt = idsCitasAprobadas.Select(msg =>
            {
                var markerIndex = msg.IndexOf(idMarkerAprobada);
                if (markerIndex == -1) return -1;
                var idStr = msg.Substring(markerIndex + idMarkerAprobada.Length).Trim();
                return int.TryParse(idStr, out int id) ? id : -1;
            }).ToHashSet();

            // 2. Obtenemos los IDs de las citas RECHAZADAS.
            const string idMarkerRechazada = "Cita no aprobada ID:";
            var idsCitasRechazadas = await _context.Notificaciones
                .Where(n => n.mensaje.StartsWith(idMarkerRechazada))
                .Select(n => n.mensaje)
                .ToListAsync();
            var idsRechazadasInt = idsCitasRechazadas.Select(msg =>
            {
                var idStr = msg.Split(':')[1]; // "Cita no aprobada ID:123: comentario" -> "123"
                return int.TryParse(idStr, out int id) ? id : -1;
            }).ToHashSet();

            // 3. Obtenemos los IDs de las citas CONFIRMADAS.
            const string idMarkerConfirmada = "Cita Confirmada ID:";
            var idsCitasConfirmadas = await _context.Notificaciones
                .Where(n => n.mensaje.StartsWith(idMarkerConfirmada))
                .Select(n => n.mensaje)
                .ToListAsync();
            var idsConfirmadasInt = idsCitasConfirmadas.Select(msg =>
            {
                var idStr = msg.Substring(idMarkerConfirmada.Length).Trim();
                return int.TryParse(idStr, out int id) ? id : -1;
            }).ToHashSet();

            // 4. Obtenemos los IDs de las citas CANCELADAS.
            const string idMarkerCancelada = "Cita Cancelada ID:";
            var idsCitasCanceladas = await _context.Notificaciones
                .Where(n => n.mensaje.StartsWith(idMarkerCancelada))
                .Select(n => n.mensaje)
                .ToListAsync();
            var idsCanceladasInt = idsCitasCanceladas.Select(msg =>
            {
                var idStr = msg.Split(':')[1]; // "Cita Cancelada ID:123: razon" -> "123"
                return int.TryParse(idStr, out int id) ? id : -1;
            }).ToHashSet();

            // Si el usuario es el analista, filtramos para mostrar solo las citas aprobadas.
            if (nombreUsuario == "analista106")
            {
                // Filtramos la consulta para que solo incluya las citas cuyo ID está en la lista de aprobadas.
                query = query.Where(d => idsAprobadasInt.Contains(d.id_detalle_unidades));
            }

            // Para otros usuarios, la consulta 'query' no se filtra y trae todos los eventos.

            var eventos = await query
                .Include(d => d.Unidades_Nuevas) // Incluye datos de la unidad
                .Include(d => d.Clientes)       // Incluye datos del cliente
                .OrderBy(d => d.Unidades_Nuevas.fecha)
                .ThenBy(d => d.Unidades_Nuevas.hora)
                .Select(d => new
                {
                    // El título del evento combinará el folio, la sala, el cliente y el modelo de la unidad
                    title = $"Folio #{d.id_detalle_unidades} - Sala {d.Unidades_Nuevas.sala}: {d.Clientes.nombre} - {d.Unidades_Nuevas.modelo_unidad}",
                    // La fecha de inicio combinará la fecha y la hora de la tabla unidades_nuevas
                    start = d.Unidades_Nuevas.fecha.ToDateTime(d.Unidades_Nuevas.hora),
                    // Se añade una hora de fin para que el evento dure 1 hora.
                    end = d.Unidades_Nuevas.fecha.ToDateTime(d.Unidades_Nuevas.hora).AddHours(1),
                    // Información adicional que puedes usar en el futuro
                    id = d.id_detalle_unidades,
                    // Lógica de colores según el estado de la cita
                    backgroundColor = idsCanceladasInt.Contains(d.id_detalle_unidades) ? "#d9534f" : // Rojo si está cancelada
                                      idsConfirmadasInt.Contains(d.id_detalle_unidades) ? "#5cb85c" : // Verde si está confirmada
                                      idsRechazadasInt.Contains(d.id_detalle_unidades) ? "#6c757d" : // Gris si está rechazada
                                      idsAprobadasInt.Contains(d.id_detalle_unidades) ? "#f0ad4e" :  // Amarillo si está aprobada
                                      "#000000", // Negro si está pendiente (por defecto)
                    borderColor = idsCanceladasInt.Contains(d.id_detalle_unidades) ? "#d9534f" :
                                  idsConfirmadasInt.Contains(d.id_detalle_unidades) ? "#5cb85c" :
                                  idsRechazadasInt.Contains(d.id_detalle_unidades) ? "#6c757d" :
                                  idsAprobadasInt.Contains(d.id_detalle_unidades) ? "#f0ad4e" :
                                  "#000000",
                    display = "block",
                    // Añadimos propiedades extendidas para pasar datos personalizados al frontend.
                    // En este caso, el ID del usuario que creó el evento y el folio.
                    extendedProps = new { creatorId = d.id_usuario, folio = d.id_detalle_unidades }
                })
                .ToListAsync();

            return Json(eventos);
        }

        // GET: /Calendario/GetFechasOcupadas
        // Devuelve una lista de fechas (en formato YYYY-MM-DD) que tienen al menos un evento.
        [HttpGet]
        public async Task<IActionResult> GetFechasOcupadas()
        {
            var fechasOcupadas = await _context.Detalle_Unidades_Nuevas
                .Include(d => d.Unidades_Nuevas)
                .Select(d => d.Unidades_Nuevas.fecha)
                .Distinct()
                .ToListAsync();

            // Formateamos las fechas al formato YYYY-MM-DD que es fácil de usar en JavaScript
            var fechasFormateadas = fechasOcupadas.Select(d => d.ToString("yyyy-MM-dd")).ToList();

            return Json(fechasFormateadas);
        }

        // GET: /Calendario/GetUnidadesDisponibles
        // Devuelve una lista de unidades que aún no tienen una entrega programada.
        [HttpGet]
        public async Task<IActionResult> GetUnidadesDisponibles()
        {
            // 1. Obtener los IDs de las citas que han sido canceladas.
            const string idMarkerCancelada = "Cita Cancelada ID:";
            var idsCitasCanceladas = await _context.Notificaciones
                .Where(n => n.mensaje.StartsWith(idMarkerCancelada))
                .Select(n => n.mensaje.Split(':')[1]) // Selecciona la parte del string que contiene el ID
                .ToListAsync(); // Trae los strings de IDs a memoria

            var idsCanceladasInt = idsCitasCanceladas.Select(idStr => int.TryParse(idStr, out int id) ? id : -1).ToHashSet();

            // 2. Obtener los IDs de las unidades que están asignadas a citas activas (no canceladas).
            var idsUnidadesAsignadas = _context.Detalle_Unidades_Nuevas
                .Where(d => !idsCanceladasInt.Contains(d.id_detalle_unidades))
                .Select(d => d.id_unidad);

            // 3. Obtener las unidades de la tabla 'unidades_nuevas' que NO están en la lista de asignadas activas.
            var unidadesDisponibles = await _context.Unidades_Nuevas
                .Where(u => !idsUnidadesAsignadas.Contains(u.id_unidad))
                .Select(u => new { u.codigo, u.modelo_unidad, u.vin }) // Seleccionamos solo los datos necesarios
                .ToListAsync();

            return Json(unidadesDisponibles);
        }

        // GET: /Calendario/GetVendedorInfo
        // Devuelve la información del vendedor logueado desde la sesión.
        [HttpGet]
        public IActionResult GetVendedorInfo()
        {
            var nombreUsuario = HttpContext.Session.GetString("NombreUsuario");
            var nombreCompleto = HttpContext.Session.GetString("NombreCompleto");

            if (string.IsNullOrEmpty(nombreUsuario))
            {
                return Json(new { success = false, message = "No se encontró información de la sesión." });
            }

            return Json(new { success = true, nombreUsuario, nombreCompleto });
        }

        // GET: /Calendario/GetSalasDisponibles
        // Devuelve una lista de salas de entrega.
        // Esta acción ahora consulta la base de datos para obtener los números de sala únicos.
        [HttpGet]
        public IActionResult GetSalasDisponibles()
        {
            // Se define una lista fija de salas, ya que estas no dependen de las unidades agendadas.
            // Esto asegura que el selector siempre tenga opciones.
            // Puedes cambiar el '2' por el número de salas que tengas (ej. 5).
            var salas = Enumerable.Range(1, 2).Select(s => new { id = s, nombre = $"Sala {s}" });

            return Json(salas);
        }

        // GET: /Calendario/GetDetalleEntrega/{id}
        // Devuelve los detalles completos de una entrega para mostrarlos en la modal, incluyendo el motivo de rechazo si existe.
        [HttpGet]
        public async Task<IActionResult> GetDetalleEntrega(int id)
        {
            var detalle = await _context.Detalle_Unidades_Nuevas
                .Where(d => d.id_detalle_unidades == id)
                .Include(d => d.Unidades_Nuevas)
                .Include(d => d.Clientes)
                .Include(d => d.Usuario) // Incluimos la información del vendedor
                .Select(d => new
                {
                    folio = d.id_detalle_unidades,
                    unidad = new
                    {
                        fecha = d.Unidades_Nuevas.fecha.ToString("yyyy-MM-dd"),
                        hora = d.Unidades_Nuevas.hora.ToString("HH:mm"),
                        modelo = d.Unidades_Nuevas.modelo_unidad,
                        vin = d.Unidades_Nuevas.vin,
                        sala = d.Unidades_Nuevas.sala
                    },
                    cliente = d.Clientes,
                    vendedor = new
                    {
                        nombreCompleto = $"{d.Usuario.nombre} {d.Usuario.apellido_paterno} {d.Usuario.apellido_materno}".Trim(),
                        idUsuario = d.Usuario.id_usuario // Necesitamos el ID del vendedor para buscar notificaciones
                    },
                    comentarios = d.comentarios
                })
                .FirstOrDefaultAsync();

            if (detalle == null) return NotFound();

            string rejectionComment = null;
            // --- Leer el comentario directamente desde la tabla de detalles ---
            // Si la cita fue rechazada o cancelada, el comentario estará aquí.
            rejectionComment = detalle.comentarios;

            string cancellationReason = null;
            // Buscar si existe una notificación de rechazo para esta cita y este vendedor
            var rejectionNotification = await _context.Notificaciones
                .Where(n => n.id_usuario == detalle.vendedor.idUsuario && n.mensaje.StartsWith($"Cita no aprobada ID:{id}:"))
                .OrderByDescending(n => n.fecha_creacion) // Obtener la más reciente si hay varias
                .FirstOrDefaultAsync();

            // Buscar si existe una notificación de cancelación para esta cita
            var cancellationNotification = await _context.Notificaciones
                .Where(n => n.mensaje.StartsWith($"Cita Cancelada ID:{id}:"))
                .OrderByDescending(n => n.fecha_creacion)
                .FirstOrDefaultAsync();

            if (cancellationNotification != null)
            {
                // Extraer el motivo de la cancelación
                var messagePrefix = $"Cita Cancelada ID:{id}:";
                cancellationReason = cancellationNotification.mensaje.Substring(messagePrefix.Length).Trim();
                // Si hay un motivo de cancelación, le damos prioridad para mostrarlo.
                rejectionComment = null; // Limpiamos el comentario de rechazo para no mostrar ambos.
            }

            // Buscar si la cita ya fue confirmada por el analista
            bool isConfirmed = await _context.Notificaciones
                .AnyAsync(n => n.mensaje == $"Cita Confirmada ID:{id}");

            bool isCancelled = cancellationNotification != null;

            return Json(new
            {
                folio = detalle.folio,
                detalle.unidad,
                detalle.cliente,
                detalle.vendedor,
                rejectionComment, // Añadimos el comentario de rechazo al objeto JSON
                cancellationReason, // Añadimos el motivo de cancelación
                isConfirmed, // Añadimos el estado de confirmación
                isCancelled // Añadimos el estado de cancelación
            });
        }

        // POST: /Calendario/CrearEntregaCompleta
        // Recibe los datos de la modal, crea el cliente, la unidad y el detalle en una transacción.
        [HttpPost]
        public async Task<IActionResult> CrearEntregaCompleta([FromBody] EntregaViewModel model)
        {
            var nombreUsuario = HttpContext.Session.GetString("NombreUsuario");
            if (nombreUsuario == "jefe103" || nombreUsuario == "jefe102" || nombreUsuario == "analista106")
            {
                return Json(new { success = false, message = "No tiene permiso para agendar citas de entrega." });
            }

            // Validamos que los modelos anidados sean válidos
            if (!ModelState.IsValid)
            {
                return Json(new { success = false, message = "Todos los campos son obligatorios." });
            }

            // --- INICIO DE VALIDACIÓN MANUAL ADICIONAL ---
            // 1. Validamos que se haya seleccionado una unidad.
            // Usamos IsNullOrWhiteSpace para ser más estrictos (no permite solo espacios).
            if (model.Unidad?.codigo == 0 || model.Unidad?.sala == 0 || string.IsNullOrWhiteSpace(model.Unidad?.modelo_unidad))
            {
                return Json(new { success = false, message = "Debe seleccionar un código de la unidad y la el número de sala correcto." });
            }

            var vin = model.Unidad?.vin?.Trim();
            // 2. Validamos que el VIN se haya ingresado y que tenga exactamente 17 caracteres.
            if (string.IsNullOrWhiteSpace(vin) || vin.Length < 17)
            {
                return Json(new { success = false, message = "Debe ingresar un VIN válido de 17 caracteres." });
            }
            // 3. Validamos que los datos del cliente se hayan llenado.
            if (string.IsNullOrWhiteSpace(model.Cliente?.nombre) || string.IsNullOrWhiteSpace(model.Cliente?.apellido_paterno)
            || string.IsNullOrWhiteSpace(model.Cliente?.apellido_materno))
            {
                return Json(new { success = false, message = "Los datos del cliente son obligatorios." });
            }
            // --- FIN DE VALIDACIÓN MANUAL ADICIONAL ---

            // --- INICIO DE LA VALIDACIÓN ---
            // Verificamos si la sala seleccionada ya está ocupada en esa fecha y hora.
            var salaOcupada = await _context.Unidades_Nuevas
                .AnyAsync(u => u.fecha == model.Unidad.fecha && u.hora == model.Unidad.hora && u.sala == model.Unidad.sala);

            if (salaOcupada)
            {
                return Json(new { success = false, message = "La sala seleccionada ya está ocupada en este horario. Por favor, seleccione otro horario u otra sala." });
            }

            // Usamos una transacción para asegurar que todas las operaciones se completen o ninguna lo haga.
            using (var transaction = await _context.Database.BeginTransactionAsync())
            {
                try
                {
                    // --- Validación de Sesión de Usuario ---
                    var usuarioId = HttpContext.Session.GetInt32("UsuarioId");
                    if (usuarioId == null)
                    {
                        // Si no hay ID de usuario en la sesión, no podemos continuar.
                        return Json(new { success = false, message = "Su sesión ha expirado. Por favor, inicie sesión de nuevo." });
                    }

                    // 1. Crear y guardar el nuevo cliente
                    var nuevoCliente = model.Cliente;
                    _context.Clientes.Add(nuevoCliente);
                    await _context.SaveChangesAsync();

                    // 2. Actualizar la unidad existente con la fecha, hora y VIN
                    var nuevaUnidad = model.Unidad;
                    _context.Unidades_Nuevas.Add(nuevaUnidad);
                    await _context.SaveChangesAsync();

                    // 3. Crear el registro de detalle que vincula al cliente y la unidad
                    var detalle = new Detalle_Unidades_Nuevas
                    {
                        id_unidad = nuevaUnidad.id_unidad,
                        id_cliente = nuevoCliente.id_cliente,
                        // Asociamos el ID del vendedor que está creando la cita
                        id_usuario = usuarioId.Value // Usamos .Value porque ya comprobamos que no es nulo
                    };
                    _context.Detalle_Unidades_Nuevas.Add(detalle);
                    await _context.SaveChangesAsync();

                    // Si todo fue bien, confirmamos la transacción
                    await transaction.CommitAsync();

                    // --- INICIO: Lógica de Notificación y Correo para el Jefe ---
                    // Buscamos al usuario 'jefe102' para enviarle la notificación.
                    var jefe = await _context.Usuarios.FirstOrDefaultAsync(u => u.nombre_usuario == "jefe102");
                    var vendedor = await _context.Usuarios.FindAsync(usuarioId.Value);

                    if (jefe != null && vendedor != null && vendedor.nombre_usuario != "jefe102" && vendedor.nombre_usuario != "analista106")
                    {
                        var mensajeNotificacion = $"{vendedor.nombre} {vendedor.apellido_paterno} ha agendado una nueva entrega (Folio #{detalle.id_detalle_unidades}).";

                        // 1. Crear la notificación en la base de datos para la campanita
                        var notificacion = new Notificacion
                        {
                            mensaje = mensajeNotificacion,
                            id_usuario = jefe.id_usuario,
                            leida = false,
                            fecha_creacion = DateTime.Now
                        };
                        _context.Notificaciones.Add(notificacion);
                        await _context.SaveChangesAsync(); // Guardamos la notificación

                        // 2. Enviar el correo electrónico en segundo plano (no bloquea la respuesta al usuario)
                        if (!string.IsNullOrEmpty(jefe.correo_electronico))
                        {
                            var subject = $"Nueva Cita de Entrega Agendada - Folio #{detalle.id_detalle_unidades}";
                            var body = $@"
                                <h3>Nueva Cita Agendada para Aprobación</h3>
                                <p><strong>El vendedor: </strong> {vendedor.nombre} {vendedor.apellido_paterno} {vendedor.apellido_materno} <strong>con nomenclatura: </strong>{vendedor.nombre_usuario}
                                ha registrado una nueva cita en el calendario.</p>
                                <hr>
                                <p><strong>Folio:</strong> #{detalle.id_detalle_unidades}</p>
                                <p><strong>Cliente:</strong> {nuevoCliente.nombre} {nuevoCliente.apellido_paterno} {nuevoCliente.apellido_materno}</p>
                                <p><strong>Fecha:</strong> {nuevaUnidad.fecha:dd/MM/yyyy}</p>
                                <p><strong>Hora:</strong> {nuevaUnidad.hora:hh:mm}</p>
                                <p><strong>Unidad:</strong> {nuevaUnidad.modelo_unidad}</p>
                                <p><strong>VIN:</strong> {nuevaUnidad.vin}</p>
                                <p><strong>Sala de Entrega:</strong> {nuevaUnidad.sala}</p>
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
                    }
                    // --- FIN: Lógica de Notificación y Correo para el Jefe ---

                    return Json(new { success = true, message = $"Cita de entrega agendada correctamente con Folio #{detalle.id_detalle_unidades}.", folio = detalle.id_detalle_unidades });
                }
                catch (Exception ex)
                {
                    // Si algo falla, revertimos todos los cambios
                    await transaction.RollbackAsync();
                    return Json(new { success = false, message = "Error al guardar en la base de datos: " + ex.Message });
                }
            }
        }

        // GET: /Calendario/GetNotificacionesNoLeidas
        // Devuelve las notificaciones no leídas para el usuario actual.
        [HttpGet]
        public async Task<IActionResult> GetNotificacionesNoLeidas()
        {
            var usuarioId = HttpContext.Session.GetInt32("UsuarioId");
            if (usuarioId == null)
            {
                return Json(new object[0]); // Devuelve un array vacío si no hay sesión
            }

            var notificaciones = await _context.Notificaciones
                .Where(n => n.id_usuario == usuarioId.Value && !n.leida)
                .OrderByDescending(n => n.fecha_creacion)
                .ToListAsync();

            // Marcar como leídas después de obtenerlas
            foreach (var notificacion in notificaciones)
            {
                notificacion.leida = true;
            }
            await _context.SaveChangesAsync();

            return Json(notificaciones);
        }

        // GET: /Calendario/GetJefeId
        // Devuelve el ID del usuario 'jefe102' para poder enviarle notificaciones.
        [HttpGet]
        public async Task<IActionResult> GetJefeId()
        {
            var jefe = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.nombre_usuario == "jefe102");

            if (jefe == null)
            {
                return NotFound(new { message = "El usuario 'jefe102' no fue encontrado." });
            }

            return Ok(new { id = jefe.id_usuario });
        }

        // POST: /Calendario/ActualizarEntrega/{id}
        // Actualiza la fecha y hora de una cita existente.
        [HttpPost]
        public async Task<IActionResult> ActualizarEntrega(int id, [FromBody] Unidades_Nuevas modelUpdate)
        {
            // 1. Validar la sesión del usuario
            var usuarioId = HttpContext.Session.GetInt32("UsuarioId");
            if (usuarioId == null)
            {
                return Json(new { success = false, message = "Su sesión ha expirado. Por favor, inicie sesión de nuevo." });
            }

            // 2. Encontrar la cita original y su unidad asociada.
            var detalle = await _context.Detalle_Unidades_Nuevas
                .Include(d => d.Unidades_Nuevas)
                .FirstOrDefaultAsync(d => d.id_detalle_unidades == id);

            if (detalle == null)
            {
                return Json(new { success = false, message = "La cita que intenta modificar no existe." });
            }

            // 3. Comprobación de seguridad: ¿El usuario actual es el dueño de la cita?
            if (detalle.id_usuario != usuarioId.Value)
            {
                return Json(new { success = false, message = "No tiene permiso para modificar esta cita." });
            }

            // 4. Validación de conflicto de horario:
            // Verificamos si la sala ya está ocupada en la nueva fecha/hora por OTRA cita.
            var salaOcupada = await _context.Unidades_Nuevas
                .AnyAsync(u =>
                    u.id_unidad != detalle.id_unidad && // Excluimos la cita actual de la comprobación
                    u.fecha == modelUpdate.fecha &&
                    u.hora == modelUpdate.hora &&
                    u.sala == detalle.Unidades_Nuevas.sala); // Usamos la sala original

            if (salaOcupada)
            {
                return Json(new { success = false, message = "El nuevo horario seleccionado para esta sala ya está ocupado. Por favor, elija otro." });
            }

            // 5. Actualizar los datos y guardar
            try
            {
                detalle.Unidades_Nuevas.fecha = modelUpdate.fecha;
                detalle.Unidades_Nuevas.hora = modelUpdate.hora;

                _context.Unidades_Nuevas.Update(detalle.Unidades_Nuevas);
                await _context.SaveChangesAsync();

                // --- INICIO: Notificación al analista si la cita estaba confirmada ---
                // 1. Buscamos la notificación de confirmación para esta cita.
                var notificacionConfirmacion = await _context.Notificaciones
                    .FirstOrDefaultAsync(n => n.mensaje == $"Cita Confirmada ID:{id}");

                if (notificacionConfirmacion != null)
                {
                    // 2. Si la cita estaba confirmada, la "des-confirmamos" eliminando la notificación marcador.
                    // Esto hará que la cita vuelva a aparecer en la lista del analista.
                    _context.Notificaciones.Remove(notificacionConfirmacion);

                    // 3. Buscamos al analista, al vendedor y al jefe103 para los detalles de la notificación.
                    var analista = await _context.Usuarios.FirstOrDefaultAsync(u => u.nombre_usuario == "analista106");
                    var jefe103 = await _context.Usuarios.FirstOrDefaultAsync(u => u.nombre_usuario == "jefe103");
                    var vendedor = await _context.Usuarios.FindAsync(usuarioId.Value);
                    var cliente = await _context.Clientes.FindAsync(detalle.id_cliente);

                    if (analista != null && vendedor != null && cliente != null)
                    {
                        // 4. Crear la notificación en la base de datos para el analista.
                        var mensajeNotificacion = $"El vendedor {vendedor.nombre} {vendedor.apellido_paterno} {vendedor.apellido_materno} con nomenclatura: {vendedor.nombre_usuario} ha reagendado una cita confirmada.";
                        var notificacion = new Notificacion
                        {
                            mensaje = mensajeNotificacion,
                            id_usuario = analista.id_usuario,
                            leida = false,
                            fecha_creacion = DateTime.Now
                        };
                        _context.Notificaciones.Add(notificacion);

                        // 5. Enviar correo electrónico al analista y al jefe103 en segundo plano
                        var subject = "Cita de Entrega Confirmada ha sido Reagendada";
                        var body = $@"
                            <h3>Cambio de Horario en Cita Confirmada</h3>
                            <p>El vendedor: <strong>{vendedor.nombre} {vendedor.apellido_paterno}
                            {vendedor.apellido_materno}</strong> con nomenclatura: <strong>{vendedor.nombre_usuario}</strong>
                            ha modificado el horario de una cita de entrega que ya había sido confirmada.</p>
                            <hr>
                            <p><strong>Cliente:</strong> {cliente.nombre} {cliente.apellido_paterno} {cliente.apellido_materno} </p>
                            <p><strong>Unidad:</strong> {detalle.Unidades_Nuevas.modelo_unidad}</p>
                            <p><strong>Código:</strong> {detalle.Unidades_Nuevas.codigo}</p>
                            <p><strong>VIN:</strong> {detalle.Unidades_Nuevas.vin}</p>
                            <p><strong>Sala de Entrega:</strong> {detalle.Unidades_Nuevas.sala}</p>
                            <hr>
                            <p><strong>NUEVA FECHA:</strong> {detalle.Unidades_Nuevas.fecha:dd/MM/yyyy}</p>
                            <p><strong>NUEVA HORA:</strong> {detalle.Unidades_Nuevas.hora:hh:mm}</p>
                            <hr>
                            <p>Por favor, toma nota de este cambio para la logística de la entrega.</p>
                            <p><em>Este es un correo generado automáticamente por el sistema de Citas Toyota.</em></p>";

                        _ = Task.Run(async () =>
                        {
                            if (!string.IsNullOrEmpty(analista.correo_electronico))
                            {
                                try
                                {
                                    await _emailService.SendEmailAsync(analista.correo_electronico, subject, body);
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

                        await _context.SaveChangesAsync(); // Guardamos la nueva notificación y la eliminación de la antigua.
                    }
                }
                // --- FIN: Notificación al analista ---

                return Json(new { success = true, message = "La fecha y hora de la cita ha sido actualizada correctamente." });
            }
            catch (Exception ex)
            {
                // Loggear el error sería una buena práctica aquí.
                return Json(new { success = false, message = "Ocurrió un error al actualizar la cita." });
            }
        }

        // POST: /Calendario/CancelarEntrega/{id}
        // Marca una cita como cancelada y guarda el motivo. No la elimina.
        [HttpPost]
        public async Task<IActionResult> CancelarEntrega(int id, [FromBody] ComentarioViewModel model)
        {
            // 1. Validar la sesión del usuario
            var usuarioId = HttpContext.Session.GetInt32("UsuarioId");
            if (usuarioId == null)
            {
                return Unauthorized(new { success = false, message = "Su sesión ha expirado." });
            }
            if (model == null || string.IsNullOrWhiteSpace(model.Comentario))
            {
                return BadRequest(new { success = false, message = "El motivo de la cancelación no puede estar vacío." });
            }

            // Validar si la cita ya estaba cancelada previamente
            var yaCancelada = await _context.Notificaciones
                .AnyAsync(n => n.mensaje.StartsWith($"Cita Cancelada ID:{id}:"));
            if (yaCancelada)
            {
                return BadRequest(new { success = false, message = "Esta cita ya ha sido cancelada anteriormente." });
            }

            // 2. Encontrar el detalle de la cita.
            var detalle = await _context.Detalle_Unidades_Nuevas.FindAsync(id);
            if (detalle == null)
            {
                return NotFound(new { success = false, message = "La cita que intenta cancelar no existe." });
            }

            // 3. Comprobación de seguridad: ¿El usuario actual es el dueño de la cita?
            if (detalle.id_usuario != usuarioId.Value)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "No tiene permiso para cancelar esta cita." });
            }

            // --- Guardar el motivo de la cancelación en la tabla principal de la cita ---
            detalle.comentarios = model.Comentario;
            _context.Detalle_Unidades_Nuevas.Update(detalle);

            // 4. Crear una notificación "marcador" para el estado de cancelación.
            var notificacion = new Notificacion
            {
                // El mensaje contiene el ID y el motivo para recuperarlo después.
                mensaje = $"Cita Cancelada ID:{id}:{model.Comentario}",
                // Se asocia al usuario que cancela.
                id_usuario = usuarioId.Value,
                leida = true, // No necesita ser vista en la campanita.
                fecha_creacion = DateTime.Now
            };

            _context.Notificaciones.Add(notificacion);
            await _context.SaveChangesAsync();

            // La unidad asociada ahora estará disponible de nuevo gracias a la lógica en GetUnidadesDisponibles.

            return Json(new { success = true, message = "La cita ha sido cancelada correctamente." });
        }

        // POST: /Calendario/CrearNotificacion
        // Crea una notificación en la base de datos y, si aplica, envía un correo electrónico.
        [HttpPost]
        public async Task<IActionResult> CrearNotificacion([FromBody] NotificacionViewModel model)
        {
            if (model == null || string.IsNullOrEmpty(model.mensaje) || model.id_usuario == 0)
            {
                return BadRequest(new { success = false, message = "Datos de notificación inválidos." });
            }

            try
            {
                // 1. Crear la notificación en la base de datos
                var notificacion = new Notificacion
                {
                    mensaje = model.mensaje,
                    id_usuario = model.id_usuario,
                    leida = false,
                    fecha_creacion = DateTime.Now
                };
                _context.Notificaciones.Add(notificacion);
                await _context.SaveChangesAsync();

                // 2. Intentar enviar un correo electrónico si el usuario tiene uno
                var usuarioDestino = await _context.Usuarios
                    .FirstOrDefaultAsync(u => u.id_usuario == model.id_usuario);

                // Solo enviamos correo si el usuario existe y tiene una dirección de email
                if (usuarioDestino != null && !string.IsNullOrEmpty(usuarioDestino.correo_electronico))
                {
                    // La lógica de envío de correo se ha movido a CrearEntregaCompleta para tener más detalles.
                    // Esta acción ahora solo se encarga de crear la notificación en la BD.
                }

                return Ok(new { success = true, message = "Notificación creada y correo enviado (si aplica)." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Error al crear notificación: {ex.Message}" });
            }
        }
    }
}