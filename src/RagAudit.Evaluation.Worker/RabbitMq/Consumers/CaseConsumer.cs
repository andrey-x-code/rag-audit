using System.Text.Json;
using System.Threading.Channels;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;
using RagAudit.Datasets;
using RagAudit.Evaluation.Metrics;
using RagAudit.Evaluation.Store;
using RagAudit.Evaluation.Store.Entities;
using RagAudit.Evaluation.Store.Entities.Enums;
using RagAudit.Evaluation.Worker.Models;
using RagAudit.Evaluation.Worker.Scoring;
using RagAudit.Rag.V1;
using RagClient = RagAudit.Rag.V1.Rag.RagClient;

namespace RagAudit.Evaluation.Worker.RabbitMq.Consumers;

/// <summary>Принимает задания RabbitMQ и сохраняет результаты их обработки.</summary>
/// <param name="database">Фабрика контекстов Evaluation.</param>
/// <param name="rag">gRPC-клиент RAG Service.</param>
/// <param name="configuration">Настройки обработки заданий и повторов.</param>
/// <param name="logger">Журнал обработки заданий.</param>
/// <param name="snapshots">Хранилище закреплённых эталонных вопросов.</param>
/// <param name="judge">Судья для оценки ответов по эталону и контексту.</param>
internal sealed class CaseConsumer(IDbContextFactory<EvaluationDbContext> database, RagClient rag,
    IConfiguration configuration, ILogger<CaseConsumer> logger, DatasetSnapshots snapshots, IAnswerJudge judge)
{
    private const ushort BatchSize = 32;
    private static readonly JsonSerializerOptions AssessmentJson = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan BatchWindow = TimeSpan.FromMilliseconds(100);
    private readonly Channel<(ulong Tag, byte[] Body)> _deliveries =
        Channel.CreateBounded<(ulong Tag, byte[] Body)>(new BoundedChannelOptions(BatchSize) { SingleReader = true });
    private readonly int _maxAttempts = configuration.GetValue("Evaluation:MaxAttempts", 3) is >= 1 and <= 10 and var count
        ? count
        : throw new InvalidOperationException("Evaluation:MaxAttempts must be between 1 and 10.");

    /// <summary>Подписывается на очередь при запуске Worker.</summary>
    /// <param name="channel">Канал подписки на задания.</param>
    /// <param name="stoppingToken">Токен завершения обработки доставок.</param>
    /// <param name="cancellationToken">Токен отмены запуска приложения.</param>
    public async Task SubscribeAsync(IChannel channel, CancellationToken stoppingToken, CancellationToken cancellationToken)
    {
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) =>
            _deliveries.Writer.WriteAsync((delivery.DeliveryTag, delivery.Body.ToArray()), stoppingToken).AsTask();
        consumer.ShutdownAsync += (_, shutdown) =>
        {
            // A channel-level protocol error is terminal. Connection shutdown is handled by automatic recovery.
            if (shutdown.Initiator == ShutdownInitiator.Peer && shutdown.ReplyCode is >= 403 and <= 406)
                _deliveries.Writer.TryComplete(new IOException($"RabbitMQ consumer channel closed: {shutdown.ReplyText}"));
            return Task.CompletedTask;
        };
        consumer.UnregisteredAsync += (_, _) =>
        {
            if (channel.IsOpen && !stoppingToken.IsCancellationRequested)
                _deliveries.Writer.TryComplete(new IOException("RabbitMQ cancelled the evaluation subscription."));
            return Task.CompletedTask;
        };

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: BatchSize, global: false, cancellationToken);
        await channel.BasicConsumeAsync(EvaluationQueues.Cases, autoAck: false, consumer, cancellationToken);
    }

    /// <summary>Собирает до 32 доставок и обрабатывает неполный батч по истечении окна сбора.</summary>
    /// <param name="channel">Канал подписки для подтверждения доставок.</param>
    /// <param name="cancellationToken">Токен завершения сессии RabbitMQ.</param>
    public async Task RunAsync(IChannel channel, CancellationToken cancellationToken)
    {
        var reader = _deliveries.Reader;
        var batch = new List<(ulong Tag, byte[] Body)>(BatchSize);
        while (await reader.WaitToReadAsync(cancellationToken))
        {
            using (var window = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                window.CancelAfter(BatchWindow);
                try
                {
                    while (batch.Count < BatchSize && await reader.WaitToReadAsync(window.Token))
                    {
                        while (batch.Count < BatchSize && reader.TryRead(out var delivery))
                            batch.Add(delivery);
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && window.IsCancellationRequested)
                {
                    logger.LogTrace("Evaluation batch window elapsed with {Count} deliveries.", batch.Count);
                }
            }

            foreach (var (tag, body) in batch)
            {
                try
                {
                    await ConsumeAsync(channel, tag, body, cancellationToken);
                }
                catch (AlreadyClosedException error) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogDebug(error, "RabbitMQ disconnected before confirming delivery {DeliveryTag}.", tag);
                }
            }

            batch.Clear();
        }
    }

    /// <summary>Проверяет сообщение и подтверждает доставку после обработки задания.</summary>
    /// <param name="channel">Канал RabbitMQ, получивший доставку.</param>
    /// <param name="deliveryTag">Идентификатор доставки на канале.</param>
    /// <param name="body">Копия тела сообщения из буфера клиента RabbitMQ.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private async Task ConsumeAsync(IChannel channel, ulong deliveryTag, byte[] body, CancellationToken cancellationToken)
    {
        CaseDelivery? message;
        try
        {
            message = JsonSerializer.Deserialize<CaseDelivery>(body);
        }
        catch (JsonException error)
        {
            logger.LogWarning(error, "Invalid evaluation message.");
            await channel.BasicRejectAsync(deliveryTag, requeue: false, cancellationToken);
            return;
        }

        if (message is null || message.RunId == Guid.Empty || string.IsNullOrWhiteSpace(message.CaseId) || message.Attempt < 1)
        {
            await channel.BasicRejectAsync(deliveryTag, requeue: false, cancellationToken);
            return;
        }

        await ProcessAsync(message, cancellationToken);
        await channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken);
    }

    /// <summary>Сохраняет результат попытки и при необходимости планирует повтор или отправку в очередь недоставленных.</summary>
    /// <param name="message">Ключ задания и номер доставленной попытки.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private async Task ProcessAsync(CaseDelivery message, CancellationToken cancellationToken)
    {
        await using var db = await database.CreateDbContextAsync(cancellationToken);
        var item = await db.Cases.AsTracking().SingleOrDefaultAsync(row => row.RunId == message.RunId &&
            row.CaseId == message.CaseId, cancellationToken);
        if (item is null || item.State != CaseState.Pending || item.Attempt != message.Attempt)
            return;

        var run = await db.Runs.SingleAsync(run => run.Id == item.RunId, cancellationToken);
        OutboxMessage? followUp = null;
        try
        {
            var answer = await rag.AnswerAsync(new AnswerRequest { IndexVersion = run.IndexVersion, Question = item.Question },
                deadline: DateTime.UtcNow.AddMinutes(2), cancellationToken: cancellationToken);
            item.ResultJson = JsonFormatter.Default.Format(answer);
            item.AssessmentJson = await AssessAsync(run, item, answer, cancellationToken);
            item.State = CaseState.Succeeded;
            item.CompletedAt = DateTimeOffset.UtcNow;
        }
        catch (RpcException error) when (!cancellationToken.IsCancellationRequested)
        {
            var retry = item.Attempt < _maxAttempts && error.StatusCode is
                StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.ResourceExhausted or StatusCode.Aborted;
            var now = DateTimeOffset.UtcNow;
            if (retry)
                item.Attempt++;
            else
            {
                item.State = CaseState.Failed;
                item.ErrorCode = error.StatusCode.ToString();
                item.CompletedAt = now;
            }

            followUp = new OutboxMessage
            {
                RunId = item.RunId, CaseId = item.CaseId, Attempt = item.Attempt, DeadLetter = !retry,
                AvailableAt = retry ? now.AddSeconds(Math.Pow(2, item.Attempt - 2)) : now
            };
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            if (followUp is not null)
            {
                db.Outbox.Add(followUp);
                await db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogDebug("Evaluation case {RunId}/{CaseId} was processed by another delivery.", message.RunId, message.CaseId);
        }
    }

    private async Task<string> AssessAsync(EvaluationRun run, EvaluationCase item, AnswerResponse answer,
        CancellationToken cancellationToken)
    {
        RetrievalAssessment? retrieval = null;
        try
        {
            var questions = await snapshots.ReadQuestionsAsync(run.CorpusVersion, run.QuestionSetVersion, cancellationToken);
            var question = questions.SingleOrDefault(question => question.CaseId == item.CaseId)
                ?? throw new InvalidDataException("The question is missing from the pinned snapshot.");
            retrieval = RetrievalAssessment.Evaluate(question, answer);
            var output = await judge.JudgeAsync(question, answer, cancellationToken);
            var assessment = AnswerScoring.Evaluate(question, answer, judge.Version, output);
            return JsonSerializer.Serialize(new SavedAssessment(judge.Version, AnswerScoring.RubricVersion, retrieval, assessment, null), AssessmentJson);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && error is
            (IOException or InvalidDataException or HttpRequestException or JsonException or OperationCanceledException or KeyNotFoundException))
        {
            logger.LogWarning(error, "Assessment failed for {RunId}/{CaseId}.", item.RunId, item.CaseId);
            var code = error switch
            {
                OperationCanceledException => "JudgeTimeout",
                HttpRequestException => "JudgeRequestFailed",
                _ => "AssessmentUnavailable"
            };
            return JsonSerializer.Serialize(new SavedAssessment(judge.Version, AnswerScoring.RubricVersion, retrieval, null, code), AssessmentJson);
        }
    }
}
