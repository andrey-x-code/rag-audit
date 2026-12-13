using Microsoft.EntityFrameworkCore;
using RagAudit.RagService.Store.Entities;
using RagAudit.RagService.Store.EntityConfigurations;

namespace RagAudit.RagService.Store;

/// <summary>Отображает версии индекса и фрагменты на таблицы PostgreSQL.</summary>
internal sealed class RagDbContext(DbContextOptions<RagDbContext> options) : DbContext(options)
{
    /// <summary>Опубликованные версии индекса.</summary>
    public DbSet<StoredIndex> Indexes => Set<StoredIndex>();

    /// <summary>Фрагменты опубликованных версий с эмбеддингами.</summary>
    public DbSet<StoredChunk> Chunks => Set<StoredChunk>();

    /// <summary>Подключает pgvector и применяет конфигурации таблиц.</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("vector");
        modelBuilder.ApplyConfiguration(new StoredIndexConfiguration());
        modelBuilder.ApplyConfiguration(new StoredChunkConfiguration());
    }
}
