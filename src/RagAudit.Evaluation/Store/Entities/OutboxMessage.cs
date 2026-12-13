namespace RagAudit.Evaluation.Store.Entities;

/// <summary>Сообщение, доступное к отправке после фиксации изменения задания.</summary>
public sealed class OutboxMessage
{
    /// <summary>Идентификатор сообщения outbox.</summary>
    public long Id { get; init; }
    
    /// <summary>Идентификатор прогона.</summary>
    public Guid RunId { get; init; }
    
    /// <summary>Идентификатор вопроса в наборе.</summary>
    public required string CaseId { get; init; }
    
    /// <summary>Номер попытки, начиная с единицы.</summary>
    public int Attempt { get; init; }
    
    /// <summary>Признак отправки в очередь недоставленных.</summary>
    public bool DeadLetter { get; init; }
    
    /// <summary>Момент, с которого сообщение можно отправить.</summary>
    public DateTimeOffset AvailableAt { get; init; }
    
    /// <summary>Время подтверждения публикации брокером.</summary>
    public DateTimeOffset? PublishedAt { get; set; }
}