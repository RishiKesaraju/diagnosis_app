using Microsoft.EntityFrameworkCore;

namespace WoundAI.Api.Data;

public class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<WoundCase> Cases => Set<WoundCase>();
    public DbSet<WoundEntry> Entries => Set<WoundEntry>();
    public DbSet<ChatMessage> Messages => Set<ChatMessage>();
    public DbSet<Feedback> Feedback => Set<Feedback>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();
        b.Entity<User>().HasMany(u => u.Cases).WithOne(c => c.User).HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<WoundCase>().HasMany(c => c.Entries).WithOne(e => e.Case).HasForeignKey(e => e.CaseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<WoundCase>().HasMany(c => c.Messages).WithOne(m => m.Case).HasForeignKey(m => m.CaseId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<Feedback>().HasOne(f => f.Entry).WithMany().HasForeignKey(f => f.EntryId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<WoundEntry>().HasIndex(e => e.CaseId);
        b.Entity<ChatMessage>().HasIndex(m => m.CaseId);
    }
}
