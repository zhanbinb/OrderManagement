using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using OrderManagement.Api.Entities;
using OrderManagement.Api.Services.AI.RAG.Models;

namespace OrderManagement.Api.Data;

public partial class ApplicationDbContext : DbContext
{
    public ApplicationDbContext()
    {
    }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Order> Orders { get; set; }
    
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();
    
    public DbSet<PendingOperation> PendingOperations => Set<PendingOperation>();
    
    public DbSet<DocumentChunkEmbedding> DocumentChunkEmbeddings
        => Set<DocumentChunkEmbedding>();
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
    
        modelBuilder.Entity<Order>()
            .HasIndex(x => x.OrderNo)
            .IsUnique();
        
        modelBuilder.Entity<Order>()
            .Property(x => x.OwnerUserId)
            .HasMaxLength(100)
            .IsRequired();
        
        modelBuilder.Entity<Order>()
            .Property(o => o.Version)
            .IsRowVersion();
        
        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.MessageId)
                .IsUnique();
        });
        
        modelBuilder.Entity<PendingOperation>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.UserId)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(x => x.OperationType)
                .HasMaxLength(50)
                .IsRequired();

            entity.HasIndex(x => new
            {
                x.UserId,
                x.Status,
                x.ExpiresAt
            });
        });
        
        modelBuilder.Entity<DocumentChunkEmbedding>(entity =>
        {
            entity.ToTable("document_chunk_embeddings");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Content)
                .IsRequired();

            entity.Property(x => x.SourceFileName)
                .HasMaxLength(255);

            entity.Property(x => x.Embedding)
                .HasColumnType("vector(1024)");

            // EF Core InMemory provider 不支持 pgvector 的 Vector 类型，
            // 模型校验会抛异常导致所有使用 InMemory 的测试失败，此处忽略该属性。
            if (Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
            {
                entity.Ignore(x => x.Embedding);
            }

            entity.HasIndex(x => x.DocumentChunkId)
                .IsUnique();
        });
    }
}
