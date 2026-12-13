using Microsoft.EntityFrameworkCore;
using RagAudit.Evaluation.Store;
using RagAudit.Evaluation.Worker.Models;

namespace RagAudit.Evaluation.Worker.RabbitMq.Producers;

/// <summary>Отправляет подтверждаемые сообщения из outbox в RabbitMQ.</summary>
/// <param name="database">Фабрика контекстов Evaluation.</param>
/// <param name="producer">Отправитель сообщений с подтверждением брокера.</param>
/// <param name="logger">Журнал публикации outbox.</param>
internal sealed class OutboxPublisher(IDbContextFactory<EvaluationDbContext> database, IProducer producer,
    ILogger<OutboxPublisher> logger)
{
    /// <summary>Отправляет готовые сообщения outbox независимо от обработки доставок.</summary>
    /// <param name="cancellationToken">Токен завершения сессии RabbitMQ.</param>
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (!await PublishAsync(cancellationToken))
                    await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
            }
            catch (IOException error) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(error, "Outbox publication interrupted. Unconfirmed records will be retried.");
                await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            }
        }
    }

    /// <summary>Публикует доступные записи outbox и фиксирует подтверждённую отправку.</summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private async Task<bool> PublishAsync(CancellationToken cancellationToken)
    {
        await using var db = await database.CreateDbContextAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var messages = await db.Outbox.FromSql($"""
            SELECT * FROM evaluation_outbox
            WHERE "PublishedAt" IS NULL AND "AvailableAt" <= {now}
            ORDER BY "AvailableAt", "Id"
            LIMIT 32 FOR UPDATE SKIP LOCKED
            """)
            .AsTracking()
            .ToListAsync(cancellationToken);
        foreach (var message in messages)
        {
            await producer.PublishAsync(message.Id, new CaseDelivery(message.RunId, message.CaseId, message.Attempt),
                message.DeadLetter, cancellationToken);
            message.PublishedAt = DateTimeOffset.UtcNow;
        }
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return messages.Count > 0;
    }
}
