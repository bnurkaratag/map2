using map2.Models;

namespace map2.Services
{
    // Controller'lardan çağrılacak log servisi
    // RabbitMQ'ya publish eder -> LogWorkerService ES'e yazar
    public class LogService
    {
        private readonly RabbitMqService _rabbit;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public LogService(RabbitMqService rabbit, IHttpContextAccessor httpContextAccessor)
        {
            _rabbit = rabbit;
            _httpContextAccessor = httpContextAccessor;
        }

        public void Log(string level, string action, string message,
                        string? userId = null, string? userEmail = null,
                        string? entityType = null, int? entityId = null,
                        string? detail = null)
        {
            var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

            var entry = new LogEntry
            {
                Level = level,
                Action = action,
                Message = message,
                UserId = userId,
                UserEmail = userEmail,
                EntityType = entityType,
                EntityId = entityId,
                
                IpAddress = ip,
                Timestamp = DateTime.UtcNow
            };

            try { _rabbit.Publish(entry); }
            catch (Exception ex)
            {
                
                Console.Error.WriteLine($"[LogService] RabbitMQ publish hatası: {ex.Message}");
            }
        }

        public void Info(string action, string message, string? userId = null,
                         string? userEmail = null, string? entityType = null, int? entityId = null)
            => Log("Info", action, message, userId, userEmail, entityType, entityId);

        public void Warning(string action, string message, string? userId = null,
                            string? userEmail = null, string? detail = null)
            => Log("Warning", action, message, userId, userEmail, detail: detail);

        public void Error(string action, string message, string? userId = null,
                          string? userEmail = null, Exception? ex = null)
            => Log("Error", action, message, userId, userEmail, detail: ex?.ToString());
    }
}
