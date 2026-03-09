using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using map2.Models;

namespace map2.Services
{
    public class LogWorkerService : Microsoft.Extensions.Hosting.BackgroundService
    {
        private readonly RabbitMqService _rabbit;
        private readonly ElasticsearchService _elastic;
        private readonly ILogger<LogWorkerService> _logger;

        public LogWorkerService(RabbitMqService rabbit, ElasticsearchService elastic, ILogger<LogWorkerService> logger)
        {
            _rabbit = rabbit;
            _elastic = elastic;
            _logger = logger;
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Worker'ın gerçekten başladığını görmek için:
            _logger.LogInformation("🚀 LogWorkerService başladı. RabbitMQ dinleniyor...");

            // RabbitMQ Subscribe callback'i muhtemelen Action<T> olduğu için
            // async işi consumer thread'ini bloklamadan Task.Run ile yürütüyoruz.
            _rabbit.Subscribe<LogEntry>(log =>
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        if (stoppingToken.IsCancellationRequested) return;

                        await _elastic.IndexLogAsync(log);
                        _logger.LogInformation("✅ Log yazıldı: {Action}", log.Action);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "❌ Log yazma hatası");
                    }
                }, stoppingToken);
            });

            // HostedService'in yaşamda kalması için:
            return Task.Delay(Timeout.Infinite, stoppingToken);
        }
    }
}