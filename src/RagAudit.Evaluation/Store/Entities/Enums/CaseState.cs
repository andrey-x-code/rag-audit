namespace RagAudit.Evaluation.Store.Entities.Enums;

/// <summary>Состояния обработки вопроса.</summary>
public enum CaseState
{
    /// <summary>Задание ожидает завершения.</summary>
    Pending,
    
    /// <summary>Ответ успешно сохранён.</summary>
    Succeeded,
    
    /// <summary>Зафиксирована окончательная ошибка.</summary>
    Failed
}