using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RagAudit.Evaluation.Store.Entities;

namespace RagAudit.Evaluation.Store.EntityConfigurations;

/// <summary>Настраивает таблицу прогонов.</summary>
internal sealed class EvaluationRunConfiguration : IEntityTypeConfiguration<EvaluationRun>
{
    public void Configure(EntityTypeBuilder<EvaluationRun> builder)
    {
        builder.ToTable("evaluation_runs").HasKey(run => run.Id);
    }
}
