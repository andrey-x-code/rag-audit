using RagAudit.Evaluation;
using RagAudit.Evaluation.Worker;
using RagAudit.Evaluation.Worker.RabbitMq;
using RagAudit.Evaluation.Worker.RabbitMq.Consumers;
using RagAudit.Evaluation.Worker.RabbitMq.Producers;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddEvaluation(builder.Configuration);
builder.Services.AddEvaluationRabbitMq();
builder.Services.AddSingleton<OutboxPublisher>();
builder.Services.AddSingleton<CaseConsumer>();
builder.Services.AddHostedService<CaseWorker>();

var app = builder.Build();
app.MapHealthChecks("/health/ready");
app.Run();
