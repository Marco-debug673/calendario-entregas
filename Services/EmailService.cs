using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;

namespace ToyotaUnidadesNuevasVentas.Services
{
    public class EmailService : IEmailService
    {
        private readonly SmtpSettings _smtpSettings;
        private readonly ILogger<EmailService> _logger;

        // Inyectamos IOptions<SmtpSettings> para acceder a la configuración
        public EmailService(IOptions<SmtpSettings> smtpSettings, ILogger<EmailService> logger)
        {
            _smtpSettings = smtpSettings.Value;
            _logger = logger;
        }

        public async Task SendEmailAsync(string toEmail, string subject, string message)
        {
            try
            {
                var mailMessage = new MailMessage(
                    from: new MailAddress(_smtpSettings.SenderEmail, _smtpSettings.SenderName),
                    to: new MailAddress(toEmail)
                );

                mailMessage.Subject = subject;
                mailMessage.Body = message;
                mailMessage.IsBodyHtml = true; // Puedes ponerlo en 'true' si envías HTML

                using (var client = new SmtpClient(_smtpSettings.Server, _smtpSettings.Port))
                {
                    client.Credentials = new NetworkCredential(_smtpSettings.Username, _smtpSettings.Password);
                    // Habilitar SSL solo si el servidor no es localhost (para que funcione con Smtp4dev)
                    client.EnableSsl = _smtpSettings.Server.ToLower() != "localhost";

                    await client.SendMailAsync(mailMessage);
                }
                _logger.LogInformation($"Correo enviado exitosamente a {toEmail}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error al enviar correo a {toEmail}");
                // Opcional: relanzar la excepción si quieres que el código que llama se entere del error.
                // throw;
            }
        }
    }
}