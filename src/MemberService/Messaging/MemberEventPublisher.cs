using System.Text.Json;
using RabbitMQ.Client;

namespace MemberService.Messaging;

public class MemberEventPublisher : IMemberEventPublisher
{
    private readonly IConfiguration _configuration;

    public MemberEventPublisher(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public async Task PublishMemberDeletedAsync(
        MemberDeletedEvent memberDeletedEvent)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(
                _configuration["RabbitMQ:ConnectionString"]
                ?? throw new InvalidOperationException(
                    "RabbitMQ configuration missing."))
        };

        await using var connection =
            await factory.CreateConnectionAsync();

        await using var channel =
            await connection.CreateChannelAsync();

        var exchange = _configuration["RabbitMQ:Exchange"]
            ?? throw new InvalidOperationException("Exchange missing.");

        var routingKey = _configuration["RabbitMQ:RoutingKey"]
            ?? throw new InvalidOperationException("Routing key missing.");

        await channel.ExchangeDeclareAsync(
            exchange: exchange,
            type: ExchangeType.Topic,
            durable: true);

        var body = JsonSerializer.SerializeToUtf8Bytes(
            memberDeletedEvent,
            new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            body: body);
    }
}