using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace RagAudit.Datasets;

/// <summary>
/// Хранит JSON-снимки по контрольным суммам и сохраняет записи прогонов.
/// </summary>
/// <param name="root">Путь к корневому каталогу хранилища снимков.</param>
internal sealed class VersionStore(string root)
{
    /// <summary>
    /// Сохраняет JSON-снимок и возвращает его SHA-256 как идентификатор версии.
    /// </summary>
    /// <typeparam name="T">Тип данных, которые читает или записывает операция.</typeparam>
    /// <param name="kind">Категория снимка и имя подкаталога.</param>
    /// <param name="value">Данные сохраняемого снимка.</param>
    /// <param name="type">Метаданные JSON для типа снимка.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<string> SaveVersionAsync<T>(string kind, T value, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, type);
        var version = Hash(bytes);
        await PublishAsync(Path.Combine(root, kind, version + ".json"), bytes, cancellationToken);
        return version;
    }

    /// <summary>
    /// Загружает снимок указанной версии после проверки его контрольной суммы.
    /// </summary>
    /// <typeparam name="T">Тип данных, которые читает или записывает операция.</typeparam>
    /// <param name="kind">Категория снимка и имя подкаталога.</param>
    /// <param name="version">Контрольная сумма запрошенного снимка в формате SHA-256.</param>
    /// <param name="type">Метаданные JSON для типа снимка.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<T> ReadVersionAsync<T>(string kind, string version, JsonTypeInfo<T> type, CancellationToken cancellationToken)
        where T : class
    {
        if (version.Length != 64 || version.Any(character => !char.IsAsciiHexDigitLower(character)))
        {
            throw new InvalidDataException($"Invalid {kind} version '{version}'.");
        }

        var path = Path.Combine(root, kind, version + ".json");
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        if (!string.Equals(Hash(bytes), version, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Version checksum mismatch in {path}.");
        }

        return Deserialize(bytes, path, type);
    }

    /// <summary>
    /// Проверяет совместимость выбранных снимков и сохраняет прогон с закреплёнными версиями.
    /// </summary>
    /// <param name="versions">Идентификаторы снимков для записи прогона.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<Run> CreateRunAsync(Versions versions, CancellationToken cancellationToken)
    {
        var json = DatasetJson.Default;
        
        var corpusTask = ReadVersionAsync("corpora", versions.CorpusVersion, json.Corpus, cancellationToken);
        var questionsTask = ReadVersionAsync("question-sets", versions.QuestionSetVersion, json.QuestionSet, cancellationToken);
        var experimentTask = ReadVersionAsync("experiments", versions.ExperimentVersion, json.Experiment, cancellationToken);
        await Task.WhenAll(corpusTask, questionsTask, experimentTask);

        DatasetImport.Validate(await questionsTask, await corpusTask);
        DatasetImport.Validate(await experimentTask);

        var run = new Run(Guid.NewGuid(), DateTimeOffset.UtcNow, versions);
        var path = Path.Combine(root, "runs", run.RunId.ToString("D") + ".json");
        await PublishAsync(path, JsonSerializer.SerializeToUtf8Bytes(run, json.Run), cancellationToken);
        return run;
    }

    /// <summary>
    /// Читает входной JSON-файл и десериализует его по переданному описанию типа.
    /// </summary>
    /// <typeparam name="T">Тип данных, которые читает или записывает операция.</typeparam>
    /// <param name="path">Путь к входному JSON-файлу.</param>
    /// <param name="type">Метаданные JSON для типа снимка.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public static async Task<T> ReadInputAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken cancellationToken)
        where T : class => Deserialize(await File.ReadAllBytesAsync(path, cancellationToken), path, type);

    /// <summary>
    /// Десериализует UTF-8 JSON с необязательной меткой BOM и указывает путь в сообщениях об ошибках.
    /// </summary>
    /// <typeparam name="T">Тип данных, которые читает или записывает операция.</typeparam>
    /// <param name="bytes">Содержимое JSON-файла в UTF-8.</param>
    /// <param name="path">Путь к файлу для сообщений об ошибках.</param>
    /// <param name="type">Метаданные JSON для типа снимка.</param>
    private static T Deserialize<T>(byte[] bytes, string path, JsonTypeInfo<T> type) where T : class
    {
        try
        {
            var json = bytes.AsSpan();
            if (json.StartsWith(System.Text.Encoding.UTF8.Preamble))
            {
                json = json[System.Text.Encoding.UTF8.Preamble.Length..];
            }

            return JsonSerializer.Deserialize(json, type) ?? throw new InvalidDataException($"Empty JSON object in {path}.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"Invalid JSON in {path}. {error.Message}", error);
        }
    }

    /// <summary>
    /// Возвращает SHA-256 в виде шестнадцатеричной строки в нижнем регистре.
    /// </summary>
    /// <param name="bytes">Байты для вычисления SHA-256.</param>
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>
    /// Публикует файл атомарным перемещением и проверяет содержимое, если файл уже существует.
    /// </summary>
    /// <param name="path">Путь публикуемого файла.</param>
    /// <param name="bytes">Содержимое публикуемого файла.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private static async Task PublishAsync(string path, byte[] bytes, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(temporary, bytes, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                File.Move(temporary, path);
            }
            catch (IOException) when (File.Exists(path))
            {
                var existing = await File.ReadAllBytesAsync(path, cancellationToken);
                if (!existing.AsSpan().SequenceEqual(bytes))
                {
                    throw new InvalidDataException($"Stored data differs at {path}.");
                }
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
