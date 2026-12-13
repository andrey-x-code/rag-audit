using System.Globalization;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;
using RagAudit.Evaluation.Worker.Models;

namespace RagAudit.Evaluation.Worker.RabbitMq;

/// <summary>Публикует задания Evaluation с подтверждением брокера.</summary>
internal interface IProducer
{
    /// <summary>Отправляет сообщение и ждёт подтверждения публикации.</summary>
    /// <param name="messageId">Идентификатор записи outbox.</param>
    /// <param name="message">Задание и номер попытки.</param>
    /// <param name="deadLetter">Признак отправки в очередь недоставленных.</param>
    /// <param name="cancellationToken">Токен отмены публикации.</param>
    Task PublishAsync(long messageId, CaseDelivery message, bool deadLetter, CancellationToken cancellationToken);
}

/// <summary>Отправляет сообщения через канал публикации RabbitMQ.</summary>
/// <param name="connection">Подключение Worker к брокеру.</param>
internal sealed class RabbitMqProducer(RabbitMqConnection connection) : IProducer
{
    /// <inheritdoc />
    public async Task PublishAsync(long messageId, CaseDelivery message, bool deadLetter, CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            MessageId = messageId.ToString(CultureInfo.InvariantCulture)
        };
        var body = JsonSerializer.SerializeToUtf8Bytes(message);
        try
        {
            await connection.Publisher.BasicPublishAsync("", deadLetter ? EvaluationQueues.DeadLetters : EvaluationQueues.Cases,
                mandatory: true, properties, body, cancellationToken);
        }
        catch (Exception error) when (error is AlreadyClosedException or PublishException)
        {
            throw new IOException("RabbitMQ did not confirm publication.", error);
        }
    }
}
