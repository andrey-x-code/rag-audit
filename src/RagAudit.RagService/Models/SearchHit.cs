namespace RagAudit.RagService.Models;

/// <summary>Содержит найденный фрагмент и его косинусное расстояние до запроса.</summary>
/// <param name="Chunk">Фрагмент, найденный в индексе.</param>
/// <param name="Distance">Косинусное расстояние от эмбеддинга фрагмента до эмбеддинга вопроса.</param>
internal sealed record SearchHit(CorpusChunk Chunk, double Distance);
