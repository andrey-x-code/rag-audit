using RagAudit.Dashboard.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddRazorComponents();

var app = builder.Build();
app.UseAntiforgery();
app.MapRazorComponents<App>();
app.MapHealthChecks("/health/ready");
app.Run();
