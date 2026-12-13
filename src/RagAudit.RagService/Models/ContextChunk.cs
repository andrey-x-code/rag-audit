namespace RagAudit.RagService.Models;

/// <summary>Содержит идентификатор и текст фрагмента для генерации.</summary>
/// <param name="Id">Идентификатор фрагмента, используемый в цитатах.</param>
/// <param name="Markdown">Текст фрагмента в формате Markdown.</param>
internal sealed record ContextChunk(string Id, string Markdown);
