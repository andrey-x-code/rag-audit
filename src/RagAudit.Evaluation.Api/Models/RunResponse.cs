namespace RagAudit.Evaluation.Api.Models;

/// <summary>Закреплённые версии и текущие счётчики прогона.</summary>
/// <param name="RunId">Идентификатор прогона.</param>
/// <param name="CorpusVersion">Версия корпуса, закреплённая за прогоном.</param>
/// <param name="QuestionSetVersion">Версия набора вопросов, закреплённая за прогоном.</param>
/// <param name="ExperimentVersion">Версия настроек эксперимента, закреплённая за прогоном.</param>
/// <param name="IndexVersion">Версия индекса RAG, по которой выполняется поиск.</param>
/// <param name="CreatedAt">Время создания прогона.</param>
/// <param name="Status">Текущий статус прогона.</param>
/// <param name="Pending">Число вопросов без окончательного результата.</param>
/// <param name="Succeeded">Число вопросов с успешно сохранённым ответом.</param>
/// <param name="Failed">Число вопросов с окончательной ошибкой.</param>
internal sealed record RunResponse(
    Guid RunId, 
    string CorpusVersion, 
    string QuestionSetVersion, 
    string ExperimentVersion,
    string IndexVersion,
    DateTimeOffset CreatedAt, 
    string Status,
    int Pending,
    int Succeeded,
    int Failed);