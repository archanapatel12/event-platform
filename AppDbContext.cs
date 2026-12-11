using EventPlatform.Models;
using Microsoft.EntityFrameworkCore;

namespace EventPlatform.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<EventSection> EventSections => Set<EventSection>();
    public DbSet<FormField> FormFields => Set<FormField>();
    public DbSet<TicketCategory> TicketCategories => Set<TicketCategory>();
    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Organization>(o =>
        {
            o.HasIndex(x => x.Email).IsUnique();
        });

        b.Entity<Event>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.OrganizationId);
            e.Property(x => x.EventDate).HasColumnType("date");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.HasOne(x => x.Organization).WithMany(o => o.Events)
                .HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<EventSection>(s =>
        {
            s.Property(x => x.Type).HasConversion<string>().HasMaxLength(20);
            s.HasOne(x => x.Event).WithMany(e => e.Sections)
                .HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<FormField>(f =>
        {
            f.Property(x => x.FieldType).HasConversion<string>().HasMaxLength(20);
            f.HasOne(x => x.Event).WithMany(e => e.FormFields)
                .HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<TicketCategory>(t =>
        {
            t.HasOne(x => x.Event).WithMany(e => e.TicketCategories)
                .HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Registration>(r =>
        {
            r.HasIndex(x => x.Code).IsUnique();
            r.HasIndex(x => new { x.EventId, x.Email });
            r.HasIndex(x => new { x.EventId, x.CreatedAt });
            r.Property(x => x.AnswersJson).HasColumnType("jsonb");
            r.HasOne(x => x.Event).WithMany(e => e.Registrations)
                .HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            // NoAction: a category with registrations cannot be removed on its own,
            // but deleting the whole event still cascades cleanly.
            r.HasOne(x => x.TicketCategory).WithMany(t => t.Registrations)
                .HasForeignKey(x => x.TicketCategoryId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
