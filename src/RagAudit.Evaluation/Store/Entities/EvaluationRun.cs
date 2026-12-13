namespace RagAudit.Evaluation.Store.Entities;

/// <summary>Прогон с закреплёнными версиями входных данных, настроек и индекса.</summary>
/// <param name="Id">Идентификатор прогона.</param>
/// <param name="CorpusVersion">Версия корпуса.</param>
/// <param name="QuestionSetVersion">Версия набора вопросов.</param>
/// <param name="ExperimentVersion">Версия настроек эксперимента.</param>
/// <param name="IndexVersion">Версия индекса RAG.</param>
/// <param name="CreatedAt">Время создания прогона.</param>
public sealed record EvaluationRun(
    Guid Id, 
    string CorpusVersion, 
    string QuestionSetVersion, 
    string ExperimentVersion,
    string IndexVersion, 
    DateTimeOffset CreatedAt);