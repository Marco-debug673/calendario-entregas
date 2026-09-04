using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;
using MailKit.Net.Smtp;
using MimeKit;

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
                // Usamos MimeMessage de MailKit en lugar de MailMessage
                var mailMessage = new MimeMessage();
                mailMessage.From.Add(new MailboxAddress(_smtpSettings.SenderName, _smtpSettings.SenderEmail));
                mailMessage.To.Add(new MailboxAddress("", toEmail));
                mailMessage.Subject = subject;

                var bodyBuilder = new BodyBuilder();
                bodyBuilder.HtmlBody = message;
                mailMessage.Body = bodyBuilder.ToMessageBody();

                // Usamos SmtpClient de MailKit
                using (var client = new SmtpClient()) // El constructor ya no necesita parámetros
                {
                    // Conectamos de forma segura usando STARTTLS en el puerto 587
                    await client.ConnectAsync(_smtpSettings.Server, _smtpSettings.Port, MailKit.Security.SecureSocketOptions.StartTls);

                    // Nos autenticamos con el usuario y la contraseña
                    await client.AuthenticateAsync(_smtpSettings.Username, _smtpSettings.Password);

                    await client.SendAsync(mailMessage);
                    await client.DisconnectAsync(true);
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