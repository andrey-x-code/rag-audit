namespace RagAudit.RagService.Models;

/// <summary>Содержит вопрос и точный контекст, передаваемый модели.</summary>
/// <param name="Question">Текст вопроса пользователя.</param>
/// <param name="ContextJson">Контекст в формате JSON, передаваемый модели.</param>
/// <param name="Chunks">Фрагменты контекста в порядке передачи модели.</param>
internal sealed record GenerationInput(string Question, string ContextJson, IReadOnlyList<ContextChunk> Chunks);
