using System.Text;
using System.Text.Json;
using RagAudit.Datasets;

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

var json = DatasetJson.Default;
try
{
    switch (args)
    {
        case ["import", var storePath, var corpusPath, var questionPath, var experimentPath]:
        {
            var corpusTask = DatasetImport.ReadCorpusAsync(corpusPath, cancellation.Token);
            var questionsTask = VersionStore.ReadInputAsync(questionPath, json.QuestionSet, cancellation.Token);
            var experimentTask = VersionStore.ReadInputAsync(experimentPath, json.Experiment, cancellation.Token);

            await Task.WhenAll(corpusTask, questionsTask, experimentTask);

            var corpus = await corpusTask;
            var questions = await questionsTask;
            var experiment = await experimentTask;
            
            DatasetImport.Validate(questions, corpus);
            DatasetImport.Validate(experiment);

            var store = new VersionStore(storePath);
            var corpusVersionTask = store.SaveVersionAsync("corpora", corpus, json.Corpus, cancellation.Token);
            var questionSetVersionTask = store.SaveVersionAsync("question-sets", questions, json.QuestionSet, cancellation.Token);
            var experimentVersionTask = store.SaveVersionAsync("experiments", experiment, json.Experiment, cancellation.Token);
            await Task.WhenAll(corpusVersionTask, questionSetVersionTask, experimentVersionTask);

            var versions = new Versions(await corpusVersionTask, await questionSetVersionTask, await experimentVersionTask);
            Console.WriteLine(JsonSerializer.Serialize(versions, json.Versions));
            return 0;

        }
        case ["create-run", var storePath, var corpusId, var questionSetId, var experimentId]:
        {
            var run = await new VersionStore(storePath)
                .CreateRunAsync(new Versions(corpusId, questionSetId, experimentId), cancellation.Token);
            Console.WriteLine(JsonSerializer.Serialize(run, json.Run));
            return 0;

        }
        default:
            Console.Error.WriteLine("""
                Usage:
                  import <store> <corpus-directory> <questions.json> <experiment.json>
                  create-run <store> <corpus-version> <question-set-version> <experiment-version>
                """);
            return 2;
    }
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    Console.Error.WriteLine("Operation canceled.");
    return 130;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or DecoderFallbackException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
