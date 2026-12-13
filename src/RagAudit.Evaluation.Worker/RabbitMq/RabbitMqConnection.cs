using RabbitMQ.Client;

namespace RagAudit.Evaluation.Worker.RabbitMq;

/// <summary>Владеет подключением и каналами RabbitMQ на время жизни Worker.</summary>
/// <param name="factory">Фабрика подключения к брокеру.</param>
internal sealed class RabbitMqConnection(ConnectionFactory factory) : IAsyncDisposable
{
    private IConnection? _connection;
    private IChannel? _publisher;
    private IChannel? _consumer;

    /// <summary>Канал с подтверждениями публикации.</summary>
    public IChannel Publisher => _publisher ?? throw new InvalidOperationException("RabbitMQ has not been initialized.");

    /// <summary>Канал подписки на задания.</summary>
    public IChannel Consumer => _consumer ?? throw new InvalidOperationException("RabbitMQ has not been initialized.");

    /// <summary>Открывает подключение, создаёт каналы и объявляет очереди при старте Worker.</summary>
    /// <param name="cancellationToken">Токен отмены запуска приложения.</param>
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _publisher = await _connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), cancellationToken);
        _consumer = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await _consumer.QueueDeclareAsync(EvaluationQueues.DeadLetters, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: cancellationToken);
        await _consumer.QueueDeclareAsync(EvaluationQueues.Cases, durable: true, exclusive: false,
            autoDelete: false, arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = "",
                ["x-dead-letter-routing-key"] = EvaluationQueues.DeadLetters
            }, cancellationToken: cancellationToken);
    }

    /// <summary>Закрывает каналы и подключение при остановке приложения.</summary>
    public async ValueTask DisposeAsync()
    {
        await using var connection = _connection;
        await using var publisher = _publisher;
        await using var consumer = _consumer;
    }
}

/// <summary>Имена очередей Evaluation в RabbitMQ.</summary>
internal static class EvaluationQueues
{
    public const string Cases = "evaluation.cases.v1";
    public const string DeadLetters = "evaluation.cases.v1.dead";
}
