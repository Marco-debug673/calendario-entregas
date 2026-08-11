using System.Threading.Tasks;

namespace ToyotaUnidadesNuevasVentas.Services
{
    public interface IEmailService
    {
        Task SendEmailAsync(string toEmail, string subject, string message);
    }
}