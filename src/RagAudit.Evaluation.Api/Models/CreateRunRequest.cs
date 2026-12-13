namespace RagAudit.Evaluation.Api.Models;

/// <summary>Версии входных данных для нового прогона.</summary>
/// <param name="CorpusVersion">Идентификатор версии корпуса.</param>
/// <param name="QuestionSetVersion">Идентификатор версии набора вопросов.</param>
/// <param name="ExperimentVersion">Идентификатор версии настроек эксперимента.</param>
internal sealed record CreateRunRequest(string CorpusVersion, string QuestionSetVersion, string ExperimentVersion);