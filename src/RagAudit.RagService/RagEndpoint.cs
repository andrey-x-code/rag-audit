using System.Text.Json;
using Grpc.Core;
using RagAudit.Rag.V1;
using RagAudit.RagService.Exceptions;
using RagAudit.RagService.Models;

namespace RagAudit.RagService;

/// <summary>Реализует gRPC-операции построения индекса и получения ответа.</summary>
/// <param name="pipeline">Сервис построения индекса и обработки вопросов.</param>
/// <param name="logger">Журнал ошибок обработки gRPC-вызовов.</param>
internal sealed class RagEndpoint(IRagPipeline pipeline, ILogger<RagEndpoint> logger) : Rag.V1.Rag.RagBase
{
    /// <summary>Проверяет входные версии и возвращает идентификатор опубликованного индекса.</summary>
    /// <param name="request">Запрос с версиями корпуса и эксперимента.</param>
    /// <param name="context">Контекст gRPC-вызова с токеном отмены.</param>
    public override Task<BuildIndexResponse> BuildIndex(BuildIndexRequest request, ServerCallContext context) => ExecuteAsync(async () =>
    {
        ValidateVersion(request.CorpusVersion, "corpus_version");
        ValidateVersion(request.ExperimentVersion, "experiment_version");
        
        var (version, count) = await pipeline.BuildAsync(request.CorpusVersion, request.ExperimentVersion, context.CancellationToken);
        return new BuildIndexResponse { IndexVersion = version, ChunkCount = count };
    });

    /// <summary>Возвращает найденные фрагменты, фактический контекст, ответ, цитаты и задержки.</summary>
    /// <param name="request">Запрос с версией индекса и текстом вопроса.</param>
    /// <param name="context">Контекст gRPC-вызова с токеном отмены.</param>
    public override Task<AnswerResponse> Answer(AnswerRequest request, ServerCallContext context) => ExecuteAsync(async () =>
    {
        ValidateVersion(request.IndexVersion, "index_version");
        
        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 8000)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "question must contain between 1 and 8000 characters."));

        var answer = await pipeline.AnswerAsync(request.IndexVersion, request.Question, context.CancellationToken)
            ?? throw new RpcException(new Status(StatusCode.NotFound, "Index version not found."));
        var response = new AnswerResponse
        {
            IndexVersion = request.IndexVersion,
            ContextJson = answer.Input.ContextJson,
            Answer = answer.Output.Answer,
            SearchMs = answer.SearchMs,
            GenerationMs = answer.GenerationMs
        };
        var chunks = answer.Hits.Select(hit => ToWire(hit.Chunk)).ToDictionary(chunk => chunk.ChunkId, StringComparer.Ordinal);
        response.RankedChunks.AddRange(answer.Hits.Select((hit, i) => new RankedChunk
        {
            Chunk = chunks[hit.Chunk.Id], Rank = i + 1, CosineDistance = hit.Distance
        }));
        response.ContextChunks.AddRange(answer.Input.Chunks.Select(chunk => chunks[chunk.Id]));
        response.CitedChunkIds.AddRange(answer.Output.CitedChunkIds);
        return response;
    });

    /// <summary>Преобразует ошибки чтения снимков и вызовов моделей в статусы gRPC.</summary>
    /// <typeparam name="T">Тип ответа gRPC.</typeparam>
    /// <param name="action">Асинхронная операция обработки запроса.</param>
    private async Task<T> ExecuteAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or TimeoutException
            or ModelConfigurationException or HttpRequestException or JsonException or KeyNotFoundException
            or InvalidOperationException or IndexOutOfRangeException)
        {
            var status = error switch
            {
                FileNotFoundException or DirectoryNotFoundException => new Status(StatusCode.NotFound, "Dataset snapshot not found."),
                InvalidDataException => new Status(StatusCode.FailedPrecondition, "Dataset snapshot is invalid for indexing."),
                ModelConfigurationException => new Status(StatusCode.FailedPrecondition, error.Message),
                TimeoutException => new Status(StatusCode.DeadlineExceeded, error.Message),
                HttpRequestException => new Status(StatusCode.Unavailable, "Model provider request failed."),
                IOException => new Status(StatusCode.Unavailable, "Dataset or model stream could not be read."),
                _ => new Status(StatusCode.DataLoss, "Model provider returned an invalid response.")
            };
            logger.LogWarning("RAG call returned {StatusCode} after {ErrorType}", status.StatusCode, error.GetType().Name);
            throw new RpcException(status);
        }
    }

    /// <summary>Проверяет формат идентификатора версии SHA-256.</summary>
    /// <param name="version">Проверяемый идентификатор версии.</param>
    /// <param name="name">Имя поля для сообщения об ошибке.</param>
    private static void ValidateVersion(string version, string name)
    {
        if (version.Length != 64 || version.Any(character => !char.IsAsciiHexDigitLower(character)))
            throw new RpcException(new Status(StatusCode.InvalidArgument, $"{name} must be a lowercase SHA-256 digest."));
    }

    /// <summary>Преобразует фрагмент и ссылки на разделы в сообщение Protobuf.</summary>
    /// <param name="chunk">Фрагмент корпуса со ссылками на исходные разделы.</param>
    private static Chunk ToWire(CorpusChunk chunk)
    {
        var result = new Chunk { ChunkId = chunk.Id, Markdown = chunk.Markdown };
        result.Sources.AddRange(chunk.SectionIds.Select(id => new SourceSection { DocumentId = chunk.DocumentId, SectionId = id }));
        return result;
    }
}
