namespace RagAudit.RagService.Models;

/// <summary>Содержит результаты поиска, контекст, ответ и задержки.</summary>
/// <param name="Hits">Фрагменты, найденные в индексе, в порядке ранжирования.</param>
/// <param name="Input">Вопрос и фактический контекст генерации.</param>
/// <param name="Output">Ответ модели и ссылки на процитированные фрагменты.</param>
/// <param name="SearchMs">Время поиска, включая эмбеддинг вопроса, в миллисекундах.</param>
/// <param name="GenerationMs">Время генерации ответа в миллисекундах.</param>
internal sealed record RagAnswer(
    List<SearchHit> Hits,
    GenerationInput Input,
    ModelAnswer Output,
    double SearchMs,
    double GenerationMs);
