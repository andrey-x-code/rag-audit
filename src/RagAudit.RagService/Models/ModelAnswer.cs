namespace RagAudit.RagService.Models;

/// <summary>Содержит ответ модели и идентификаторы процитированных фрагментов.</summary>
/// <param name="Answer">Текст ответа модели.</param>
/// <param name="CitedChunkIds">Идентификаторы фрагментов, на которые ссылается ответ.</param>
internal sealed record ModelAnswer(string Answer, string[] CitedChunkIds);
