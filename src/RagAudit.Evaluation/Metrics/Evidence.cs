namespace RagAudit.Evaluation.Metrics;

/// <summary>Фрагмент контекста, подтверждающий утверждение.</summary>
/// <param name="ChunkId">Идентификатор фрагмента в контексте генерации.</param>
/// <param name="Quote">Дословная цитата из фрагмента.</param>
public sealed record Evidence(string ChunkId, string Quote);
