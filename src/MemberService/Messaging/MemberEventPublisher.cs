using System.Text.Json;
using RabbitMQ.Client;

namespace MemberService.Messaging;

public class MemberEventPublisher : IMemberEventPublisher
{
    private readonly IConfiguration _configuration;

    // Dependency injection for RabbitMQ configuration
    public MemberEventPublisher(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    // Publish an event when a member is deleted
    public async Task PublishMemberDeletedAsync(
        MemberDeletedEvent memberDeletedEvent)
    {
        // Configure the RabbitMQ connection
        var factory = new ConnectionFactory
        {
            Uri = new Uri(
                _configuration["RabbitMQ:ConnectionString"]
                ?? throw new InvalidOperationException(
                    "RabbitMQ configuration missing."))
        };

        // Connect to RabbitMQ
        await using var connection =
            await factory.CreateConnectionAsync();

        // Enable publisher confirmations
        var channelOptions = new CreateChannelOptions(
            publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);

        await using var channel =
            await connection.CreateChannelAsync(channelOptions);

        // Read exchange and routing key from configuration
        var exchange = _configuration["RabbitMQ:Exchange"]
            ?? throw new InvalidOperationException(
                "Exchange missing.");

        var routingKey = _configuration["RabbitMQ:RoutingKey"]
            ?? throw new InvalidOperationException(
                "Routing key missing.");

        // Declare a durable topic exchange
        await channel.ExchangeDeclareAsync(
            exchange: exchange,
            type: ExchangeType.Topic,
            durable: true);

        // Serialize the event to JSON using camelCase
        var body = JsonSerializer.SerializeToUtf8Bytes(
            memberDeletedEvent,
            new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

        // Configure a persistent JSON message
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = memberDeletedEvent.EventId.ToString()
        };

        // Publish and detect unconfirmed or unroutable messages
        await channel.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: true,
            basicProperties: properties,
            body: body);
    }
}