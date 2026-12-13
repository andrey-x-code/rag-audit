using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector;
using Pgvector.EntityFrameworkCore;
using RagAudit.RagService.Models;
using RagAudit.RagService.Store.Entities;

namespace RagAudit.RagService.Store;

/// <summary>Читает, публикует и ищет фрагменты версий индекса через EF Core.</summary>
/// <param name="database">Контекст базы данных индексов.</param>
internal sealed class IndexStore(RagDbContext database)
{
    /// <summary>Возвращает настройки и число фрагментов опубликованной версии.</summary>
    /// <param name="version">Идентификатор опубликованной версии индекса.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<(IndexDefinition Definition, int Count)?> FindAsync(string version, CancellationToken cancellationToken)
    {
        var row = await database.Indexes.SingleOrDefaultAsync(index => index.Version == version, cancellationToken);
        return row is null 
            ? null 
            : (
                new IndexDefinition(
                    row.Version, row.CorpusVersion, row.ExperimentVersion,
                    row.EmbeddingModel, row.GenerationModel, row.Prompt, 
                    row.TopK, row.Provider),
                row.ChunkCount
              );
    }

    /// <summary>Атомарно публикует версию и все её фрагменты. При параллельной публикации сохраняется первая версия.</summary>
    /// <param name="index">Настройки выбранной версии индекса.</param>
    /// <param name="chunks">Все фрагменты версии с рассчитанными эмбеддингами.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task PublishAsync(IndexDefinition index, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken)
    {
        database.Indexes.Add(new StoredIndex(
            index.Version, index.CorpusVersion, index.ExperimentVersion,
            index.EmbeddingModel, index.GenerationModel, index.Prompt,
            index.TopK, index.Provider, chunks.Count));
        
        database.Chunks.AddRange(chunks.Select(item => new StoredChunk(
            index.Version, item.Chunk.Id, item.Chunk.Markdown,
            item.Chunk.DocumentId, item.Chunk.SectionIds, new Vector(item.Embedding))));

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "rag_indexes_pkey" })
        {
            // Конкурирующий запрос уже сохранил индекс. EF Core откатил текущую запись целиком.
            database.ChangeTracker.Clear();
        }
    }

    /// <summary>Возвращает ближайшие фрагменты версии в порядке возрастания косинусного расстояния.</summary>
    /// <param name="index">Настройки выбранной версии индекса.</param>
    /// <param name="embedding">Вектор поискового запроса.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<List<SearchHit>> SearchAsync(IndexDefinition index, float[] embedding, CancellationToken cancellationToken)
    {
        var query = new Vector(embedding);
        var rows = await database.Chunks
            .Where(chunk => chunk.IndexVersion == index.Version)
            .Select(chunk => new 
            { 
                chunk.ChunkId, 
                chunk.Markdown, 
                chunk.DocumentId, 
                chunk.SectionIds,
                Distance = chunk.Embedding.CosineDistance(query) 
            })
            .OrderBy(row => row.Distance)
            .ThenBy(row => EF.Functions.Collate(row.ChunkId, "C"))
            .Take(index.TopK)
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(row => 
            new SearchHit(new CorpusChunk(row.ChunkId, row.Markdown, row.DocumentId, row.SectionIds), row.Distance));
    }
}
