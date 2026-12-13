using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using RagAudit.Datasets;
using RagAudit.Evaluation;
using RagAudit.Evaluation.Api;
using RagAudit.Evaluation.Store;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEvaluation(builder.Configuration);
builder.Services.AddSingleton(new DatasetSnapshots(builder.Configuration["Evaluation:DatasetStore"] ?? ".artifacts/dataset-store"));
builder.Services.AddScoped<IRunService, RunService>();

var app = builder.Build();
await using (var db = await app.Services.GetRequiredService<IDbContextFactory<EvaluationDbContext>>().CreateDbContextAsync())
    await db.Database.MigrateAsync(app.Lifetime.ApplicationStopping);
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapHealthChecks("/health/ready");
app.MapRuns();
await app.RunAsync();
