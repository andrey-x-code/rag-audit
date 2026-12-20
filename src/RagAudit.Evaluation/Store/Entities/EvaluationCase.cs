using RagAudit.Evaluation.Store.Entities.Enums;

namespace RagAudit.Evaluation.Store.Entities;

/// <summary>Задание с текущей попыткой и единственным итогом по вопросу.</summary>
public sealed class EvaluationCase
{
    /// <summary>Идентификатор прогона.</summary>
    public Guid RunId { get; init; }
    
    /// <summary>Идентификатор вопроса в наборе.</summary>
    public required string CaseId { get; init; }
    
    /// <summary>Текст вопроса для RAG Service.</summary>
    public required string Question { get; init; }
    
    /// <summary>Номер попытки, начиная с единицы.</summary>
    public int Attempt { get; set; } = 1;
    
    /// <summary>Текущее состояние задания.</summary>
    public CaseState State { get; set; }
    
    /// <summary>Ответ RAG в формате JSON после успешной обработки.</summary>
    public string? ResultJson { get; set; }

    /// <summary>Версионированная оценка ответа или код ошибки судьи.</summary>
    public string? AssessmentJson { get; set; }
    
    /// <summary>Код окончательной ошибки задания.</summary>
    public string? ErrorCode { get; set; }
    
    /// <summary>Время завершения задания.</summary>
    public DateTimeOffset? CompletedAt { get; set; }
}