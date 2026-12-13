using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RagAudit.RagService.Models;

namespace RagAudit.RagService.ModelProviders;

/// <summary>Реализует воспроизводимые модели для интеграционных тестов.</summary>
internal sealed partial class DeterministicModels : IModelProvider
{
    /// <summary>Версия заглушки, входящая в идентификатор индекса.</summary>
    public string Revision => "deterministic-v1";

    /// <inheritdoc/>
    public Task<float[]> EmbedAsync(string model, string input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var vector = new float[1536];
        foreach (var word in Words(input).Distinct(StringComparer.Ordinal))
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(model + "\n" + word));
            vector[BinaryPrimitives.ReadUInt16LittleEndian(hash) % vector.Length] += 1;
        }

        if (!vector.Any(value => value > 0))
            vector[0] = 1;
        
        return Task.FromResult(vector);
    }

    /// <inheritdoc/>
    public Task<ModelAnswer> GenerateAsync(string model, string prompt, GenerationInput input, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        
        var questionWords = Words(input.Question).Where(word => word.Length >= 4).ToHashSet(StringComparer.Ordinal);
        var best = input.Chunks
            .SelectMany(chunk => Sentences().Split(chunk.Markdown).Select(sentence => (chunk.Id, Text: sentence.Trim())))
            .Where(sentence => !sentence.Text.StartsWith('#'))
            .Select(sentence => (sentence.Id, sentence.Text, Score: Words(sentence.Text).Distinct().Count(questionWords.Contains)))
            .DefaultIfEmpty((Id: "", Text: "", Score: 0))
            .MaxBy(sentence => sentence.Score);
        
        return Task.FromResult(best.Score > 0
            ? new ModelAnswer(best.Text, [best.Id])
            : new ModelAnswer("В предоставленном контексте нет сведений для ответа.", []));
    }

    /// <summary>Извлекает слова и числа из текста в нижнем регистре.</summary>
    /// <param name="text">Текст для извлечения слов и чисел.</param>
    private static IEnumerable<string> Words(string text) => WordPattern().Matches(text.ToLowerInvariant()).Select(match => match.Value);

    /// <summary>Распознаёт последовательности букв и цифр.</summary>
    [GeneratedRegex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex WordPattern();

    /// <summary>Распознаёт границы предложений и переносы строк.</summary>
    [GeneratedRegex(@"(?<=[.!?])\s+|\n+", RegexOptions.CultureInvariant)]
    private static partial Regex Sentences();
}
