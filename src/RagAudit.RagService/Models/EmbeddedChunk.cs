namespace RagAudit.RagService.Models;

/// <summary>Объединяет фрагмент корпуса с рассчитанным эмбеддингом.</summary>
/// <param name="Chunk">Фрагмент исходного корпуса.</param>
/// <param name="Embedding">Вектор эмбеддинга фрагмента.</param>
internal sealed record EmbeddedChunk(CorpusChunk Chunk, float[] Embedding);
