using RagAudit.Datasets;
using RagAudit.Evaluation.Metrics;
using RagAudit.Rag.V1;

namespace RagAudit.Evaluation.Worker.Scoring;

/// <summary>Оценивает ответ генератора по эталону и фактическому контексту.</summary>
internal interface IAnswerJudge
{
    /// <summary>Идентификатор версии судьи.</summary>
    string Version { get; }
    /// <summary>Возвращает структурированную оценку ответа.</summary>
    /// <param name="question">Вопрос и его эталонные данные.</param>
    /// <param name="response">Ответ генератора и переданный ему контекст.</param>
    /// <param name="cancellationToken">Токен отмены оценки.</param>
    Task<JudgeOutput> JudgeAsync(Question question, AnswerResponse response, CancellationToken cancellationToken);
}
