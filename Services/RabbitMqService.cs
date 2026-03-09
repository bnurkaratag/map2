using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text;
using System.Text.Json;

namespace map2.Services
{
    public class RabbitMqService : IDisposable
    {
        private readonly IConnection _connection;
        private readonly IModel _channel;
        private const string QueueName = "map_logs";

        public RabbitMqService(IConfiguration config)
        {
            var factory = new ConnectionFactory
            {
                HostName = config["RabbitMQ:Host"] ?? "localhost",
                Port = int.Parse(config["RabbitMQ:Port"] ?? "5672"),
                UserName = config["RabbitMQ:User"] ?? "guest",
                Password = config["RabbitMQ:Password"] ?? "guest"
            };

            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();

            // Kuyruk yoksa oluştur (durable: sunucu restart'ta kaybolmaz)
            _channel.QueueDeclare(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null
            );
        }

        // Mesajı kuyruğa yazar
        public void Publish<T>(T message)
        {
            var json = JsonSerializer.Serialize(message);
            var body = Encoding.UTF8.GetBytes(json);

            var props = _channel.CreateBasicProperties();
            props.Persistent = true; // sunucu restart'ta kaybolmasın

            _channel.BasicPublish(
                exchange: "",
                routingKey: QueueName,
                basicProperties: props,
                body: body
            );
        }

        // Kuyruğu dinler, gelen mesajı callback ile işler
        public void Subscribe<T>(Action<T> onMessage)
        {
            var consumer = new EventingBasicConsumer(_channel);

            consumer.Received += (_, ea) =>
            {
                try
                {
                    var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                    var obj = JsonSerializer.Deserialize<T>(json);
                    if (obj != null) onMessage(obj);
                    _channel.BasicAck(ea.DeliveryTag, multiple: false);
                }
                catch
                {
                    // Hata olursa kuyruğa geri at
                    _channel.BasicNack(ea.DeliveryTag, multiple: false, requeue: true);
                }
            };

            _channel.BasicConsume(queue: QueueName, autoAck: false, consumer: consumer);
        }

        public void Dispose()
        {
            _channel?.Close();
            _connection?.Close();
        }
    }
}