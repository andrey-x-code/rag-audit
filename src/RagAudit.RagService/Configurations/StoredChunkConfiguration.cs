using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RagAudit.RagService.Store;
using RagAudit.RagService.Store.Entities;

namespace RagAudit.RagService.Configurations;

/// <summary>Настраивает таблицу фрагментов и их эмбеддингов.</summary>
internal sealed class StoredChunkConfiguration : IEntityTypeConfiguration<StoredChunk>
{
    public void Configure(EntityTypeBuilder<StoredChunk> builder)
    {
        builder.ToTable("rag_chunks", table =>
            table.HasCheckConstraint("rag_chunks_section_ids_check", "cardinality(section_ids) > 0"));
        builder.HasKey(row => new { row.IndexVersion, row.ChunkId }).HasName("rag_chunks_pkey");

        builder.Property(row => row.IndexVersion).HasColumnName("index_version");
        builder.Property(row => row.ChunkId).HasColumnName("chunk_id");
        builder.Property(row => row.Markdown).HasColumnName("markdown");
        builder.Property(row => row.DocumentId).HasColumnName("document_id");
        builder.Property(row => row.SectionIds).HasColumnName("section_ids");
        builder.Property(row => row.Embedding).HasColumnName("embedding").HasColumnType("vector(1536)");
        
        builder
            .HasOne<StoredIndex>()
            .WithMany()
            .HasForeignKey(row => row.IndexVersion)
            .HasConstraintName("rag_chunks_index_version_fkey")
            .OnDelete(DeleteBehavior.NoAction);
    }
}
