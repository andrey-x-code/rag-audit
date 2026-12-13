using Pgvector;

namespace RagAudit.RagService.Store.Entities;

/// <summary>Строка фрагмента с исходными разделами и вектором эмбеддинга.</summary>
/// <param name="IndexVersion">Идентификатор версии индекса, которой принадлежит фрагмент.</param>
/// <param name="ChunkId">Идентификатор фрагмента внутри версии индекса.</param>
/// <param name="Markdown">Текст фрагмента в формате Markdown.</param>
/// <param name="DocumentId">Идентификатор исходного документа.</param>
/// <param name="SectionIds">Идентификаторы разделов, вошедших во фрагмент.</param>
/// <param name="Embedding">Вектор эмбеддинга фрагмента.</param>
internal sealed record StoredChunk(
    string IndexVersion,
    string ChunkId,
    string Markdown,
    string DocumentId,
    string[] SectionIds,
    Vector Embedding);
