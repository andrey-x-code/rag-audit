namespace RagAudit.RagService.Models;

/// <summary>Фрагмент Markdown с идентификаторами документа и исходных разделов.</summary>
/// <param name="Id">Идентификатор фрагмента.</param>
/// <param name="Markdown">Текст фрагмента в формате Markdown.</param>
/// <param name="DocumentId">Идентификатор исходного документа.</param>
/// <param name="SectionIds">Идентификаторы разделов, вошедших во фрагмент.</param>
internal sealed record CorpusChunk(string Id, string Markdown, string DocumentId, string[] SectionIds);
