using RagAudit.Evaluation.Store.Entities.Enums;

namespace RagAudit.Evaluation.Metrics;

/// <summary>Диагноз по результатам обработки вопроса.</summary>
public enum CaseDiagnosis
{
    /// <summary>Эталонный источник отсутствует среди первых пяти результатов и в контексте.</summary>
    SearchMiss,

    /// <summary>Эталонный источник найден в первых пяти результатах, но отсутствует в контексте генерации.</summary>
    ContextLoss,

    /// <summary>Ответ не прошёл одну из проверок фактов, утверждений, цитат или отказа.</summary>
    GenerationError,

    /// <summary>Генератор корректно отказался отвечать на вопрос без ответа в корпусе.</summary>
    CorrectRefusal,

    /// <summary>Обработка кейса завершилась техническим сбоем.</summary>
    TechnicalFailure,

    /// <summary>Для завершённого кейса отсутствует оценка ответа.</summary>
    AssessmentUnavailable,

    /// <summary>Проверки не выявили ошибок в ответе.</summary>
    NoError
}

/// <summary>Определяет этап, на котором возникло расхождение или сбой.</summary>
public static class CaseDiagnostics
{
    /// <summary>Классифицирует завершённый кейс по результатам поиска и оценки ответа.</summary>
    /// <param name="state">Состояние обработки кейса.</param>
    /// <param name="retrieval">Оценка поиска и контекста, если она доступна.</param>
    /// <param name="answer">Оценка ответа, если она доступна.</param>
    public static CaseDiagnosis? Classify(CaseState state, RetrievalAssessment? retrieval, AnswerAssessment? answer)
    {
        if (state == CaseState.Pending)
            return null;
        if (state == CaseState.Failed)
            return CaseDiagnosis.TechnicalFailure;

        if (retrieval is { SourceInContext: false })
            return retrieval.HitAt5 ? CaseDiagnosis.ContextLoss : CaseDiagnosis.SearchMiss;

        if (answer is null)
            return CaseDiagnosis.AssessmentUnavailable;
        if (answer.Refusal is { } refusal)
            return refusal.Passed ? CaseDiagnosis.CorrectRefusal : CaseDiagnosis.GenerationError;

        return answer.Facts.Any(fact => !fact.Verdict.Passed) ||
               answer.Grounding is not { Passed: true } ||
               answer.Citations is { Passed: false }
            ? CaseDiagnosis.GenerationError : CaseDiagnosis.NoError;
    }
}
