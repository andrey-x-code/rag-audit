namespace RagAudit.RagService.Store.Entities;

/// <summary>Строка версии индекса с настройками эксперимента и числом фрагментов.</summary>
/// <param name="Version">Идентификатор версии индекса.</param>
/// <param name="CorpusVersion">Идентификатор снимка корпуса.</param>
/// <param name="ExperimentVersion">Идентификатор снимка эксперимента.</param>
/// <param name="EmbeddingModel">Идентификатор модели эмбеддингов.</param>
/// <param name="GenerationModel">Идентификатор модели генерации.</param>
/// <param name="Prompt">Системная инструкция для генерации.</param>
/// <param name="TopK">Максимальное число результатов поиска.</param>
/// <param name="Provider">Версия провайдера моделей.</param>
/// <param name="ChunkCount">Число фрагментов в опубликованном индексе.</param>
internal sealed record StoredIndex(
    string Version,
    string CorpusVersion,
    string ExperimentVersion,
    string EmbeddingModel,
    string GenerationModel,
    string Prompt,
    int TopK,
    string Provider,
    int ChunkCount);
