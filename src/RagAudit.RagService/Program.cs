using Microsoft.EntityFrameworkCore;
using RagAudit.RagService;
using RagAudit.RagService.Store;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRagServices(builder.Configuration);
await using var app = builder.Build();

{
    var factory = app.Services.GetRequiredService<IDbContextFactory<RagDbContext>>();
    var cancellationToken = app.Lifetime.ApplicationStopping;
    await using var database = await factory.CreateDbContextAsync(cancellationToken);
    await database.Database.MigrateAsync(cancellationToken);
}

app.MapHealthChecks("/health/ready");
app.MapGrpcService<RagEndpoint>();
await app.RunAsync();
