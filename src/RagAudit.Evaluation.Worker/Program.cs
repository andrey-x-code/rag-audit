using RagAudit.Datasets;
using RagAudit.Evaluation;
using RagAudit.Evaluation.Worker;
using RagAudit.Evaluation.Worker.RabbitMq;
using RagAudit.Evaluation.Worker.RabbitMq.Consumers;
using RagAudit.Evaluation.Worker.RabbitMq.Producers;
using RagAudit.Evaluation.Worker.Scoring;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddEvaluation(builder.Configuration);
builder.Services.AddEvaluationRabbitMq();
builder.Services.AddSingleton<OutboxPublisher>();
builder.Services.AddSingleton(new DatasetSnapshots(builder.Configuration["Evaluation:DatasetStore"] ?? ".artifacts/dataset-store"));
builder.Services.AddHttpClient<OpenAiAnswerJudge>(client => client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.AddSingleton<DeterministicAnswerJudge>();
builder.Services.AddSingleton<IAnswerJudge>(services => builder.Configuration["Evaluation:JudgeProvider"] switch
{
    null or "OpenAI" => services.GetRequiredService<OpenAiAnswerJudge>(),
    "Deterministic" => services.GetRequiredService<DeterministicAnswerJudge>(),
    var provider => throw new InvalidOperationException($"Unknown Evaluation:JudgeProvider '{provider}'.")
});
builder.Services.AddSingleton<CaseConsumer>();
builder.Services.AddHostedService<CaseWorker>();

var app = builder.Build();
app.MapHealthChecks("/health/ready");
app.Run();
