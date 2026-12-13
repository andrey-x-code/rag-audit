using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RagAudit.Datasets;
using RagAudit.RagService.Exceptions;
using RagAudit.RagService.ModelProviders;
using RagAudit.RagService.Models;
using RagAudit.RagService.Store;

namespace RagAudit.RagService;

/// <summary>Описывает построение индекса и получение ответа по его версии.</summary>
internal interface IRagPipeline
{
    /// <summary>Строит индекс по версиям корпуса и эксперимента.</summary>
    /// <param name="corpusVersion">Идентификатор снимка корпуса.</param>
    /// <param name="experimentVersion">Идентификатор снимка эксперимента.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task<(string Version, int Count)> BuildAsync(string corpusVersion, string experimentVersion, CancellationToken cancellationToken);
    
    /// <summary>Выполняет вопрос по опубликованной версии индекса.</summary>
    /// <param name="version">Идентификатор версии индекса для поиска.</param>
    /// <param name="question">Текст вопроса пользователя.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task<RagAnswer?> AnswerAsync(string version, string question, CancellationToken cancellationToken);
}

/// <inheritdoc/>
internal sealed class RagPipeline(DatasetSnapshots snapshots, MarkdownChunker chunker, IndexStore indexes,
    IModelProvider models, ModelTimeouts timeouts) : IRagPipeline
{
    /// <inheritdoc/>
    public async Task<(string Version, int Count)> BuildAsync(string corpusVersion, string experimentVersion, CancellationToken cancellationToken)
    {
        var identity = $"{MarkdownChunker.Revision}\n{models.Revision}\n{corpusVersion}\n{experimentVersion}";
        var version = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        if (await indexes.FindAsync(version, cancellationToken) is { } existing)
            return (version, existing.Count);

        var corpus = await snapshots.ReadCorpusAsync(corpusVersion, cancellationToken);
        var experiment = await snapshots.ReadExperimentAsync(experimentVersion, cancellationToken);
        
        var index = new IndexDefinition(version, corpusVersion, experimentVersion, experiment.EmbeddingModel,
            experiment.GenerationModel, experiment.Prompt, experiment.TopK, models.Revision);
        var chunks = new List<EmbeddedChunk>();
        foreach (var chunk in chunker.Split(corpus, experiment.ChunkSizeTokens))
            chunks.Add(new EmbeddedChunk(chunk, await EmbedAsync(index, chunk.Markdown, cancellationToken)));

        if (chunks.Count == 0)
            throw new InvalidDataException("The corpus contains no chunks.");

        await indexes.PublishAsync(index, chunks, cancellationToken);
        return (version, chunks.Count);
    }

    /// <inheritdoc/>
    public async Task<RagAnswer?> AnswerAsync(string version, string question, CancellationToken cancellationToken)
    {
        var search = Stopwatch.StartNew();
        
        var existing = await indexes.FindAsync(version, cancellationToken);
        if (existing is null)
            return null;
        var index = existing.Value.Definition;
        if (index.Provider != models.Revision)
            throw new ModelConfigurationException("Select the model provider used to build the index.");

        var embedding = await EmbedAsync(index, question, cancellationToken);
        var hits = await indexes.SearchAsync(index, embedding, cancellationToken);
        
        search.Stop();

        var chunks = hits.Select(hit => new ContextChunk(hit.Chunk.Id, hit.Chunk.Markdown)).ToArray();
        var input = new GenerationInput(question, JsonSerializer.Serialize(chunks, RagJson.Options), chunks);
        
        var generation = Stopwatch.StartNew();
        
        var answer = await ModelTimeouts.CallAsync(token => models.GenerateAsync(index.GenerationModel, index.Prompt, input, token),
            timeouts.Generation, "Generation", cancellationToken);
        
        generation.Stop();

        var allowed = chunks.Select(chunk => chunk.Id).ToHashSet(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(answer.Answer) || answer.CitedChunkIds.Any(id => !allowed.Contains(id)))
            throw new JsonException("The model returned an empty answer or cited an unknown chunk.");

        var output = answer with { CitedChunkIds = answer.CitedChunkIds.Distinct(StringComparer.Ordinal).ToArray() };
        return new RagAnswer(hits, input, output, search.Elapsed.TotalMilliseconds, generation.Elapsed.TotalMilliseconds);
    }

    /// <summary>Получает эмбеддинг закреплённой моделью и проверяет его размерность и значения.</summary>
    /// <param name="index">Настройки выбранной версии индекса.</param>
    /// <param name="text">Текст фрагмента или вопроса для получения эмбеддинга.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private async Task<float[]> EmbedAsync(IndexDefinition index, string text, CancellationToken cancellationToken)
    {
        var embedding = await ModelTimeouts.CallAsync(token => models.EmbedAsync(index.EmbeddingModel, text, token),
            timeouts.Embedding, "Embedding", cancellationToken);
        if (embedding.Length != 1536 || !embedding.All(float.IsFinite) || !embedding.Any(value => value != 0))
            throw new JsonException("The model returned an invalid embedding.");
        return embedding;
    }

}

/// <summary>Хранит ограничения времени для вызовов эмбеддинга и генерации.</summary>
/// <param name="Embedding">Предельное время вызова модели эмбеддингов.</param>
/// <param name="Generation">Предельное время вызова модели генерации.</param>
internal sealed record ModelTimeouts(TimeSpan Embedding, TimeSpan Generation)
{
    /// <summary>Выполняет вызов с тайм-аутом модели и поддерживает отмену запроса.</summary>
    /// <typeparam name="T">Тип результата вызова модели.</typeparam>
    /// <param name="call">Вызов модели, принимающий токен отмены.</param>
    /// <param name="timeout">Предельная длительность вызова.</param>
    /// <param name="operation">Название операции для сообщения о тайм-ауте.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public static async Task<T> CallAsync<T>(Func<CancellationToken, Task<T>> call, TimeSpan timeout,
        string operation, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            var result = await call(deadline.Token);
            deadline.Token.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException error) when (deadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"{operation} exceeded its model timeout.", error);
        }
    }
}
