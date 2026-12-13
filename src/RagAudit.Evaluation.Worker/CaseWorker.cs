using RagAudit.Evaluation.Worker.RabbitMq;
using RagAudit.Evaluation.Worker.RabbitMq.Consumers;
using RagAudit.Evaluation.Worker.RabbitMq.Producers;

namespace RagAudit.Evaluation.Worker;

/// <summary>Инициализирует RabbitMQ и запускает обработку заданий Evaluation.</summary>
/// <param name="connection">Подключение Worker к брокеру.</param>
/// <param name="publisher">Публикатор записей outbox.</param>
/// <param name="consumer">Консьюмер заданий Evaluation.</param>
/// <param name="lifetime">Жизненный цикл приложения.</param>
internal sealed class CaseWorker(RabbitMqConnection connection, OutboxPublisher publisher, CaseConsumer consumer,
    IHostApplicationLifetime lifetime) : BackgroundService
{
    /// <summary>Открывает подключение и подписывается на очередь при запуске приложения.</summary>
    /// <param name="cancellationToken">Токен отмены запуска приложения.</param>
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await connection.InitializeAsync(cancellationToken);
        await consumer.SubscribeAsync(connection.Consumer, lifetime.ApplicationStopping, cancellationToken);
        await base.StartAsync(cancellationToken);
    }

    /// <summary>Координирует публикацию outbox и обработку доставок до остановки.</summary>
    /// <param name="stoppingToken">Токен остановки фонового сервиса.</param>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var processing = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var consuming = consumer.RunAsync(connection.Consumer, processing.Token);
        var publishing = publisher.RunAsync(processing.Token);
        await Task.WhenAny(publishing, consuming);
        await processing.CancelAsync();
        await Task.WhenAll(publishing, consuming);
    }
}
