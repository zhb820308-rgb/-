using Microsoft.EntityFrameworkCore;
using HullParametricSystem.Core;
using HullParametricSystem.Core.Entities;

namespace HullParametricSystem.Data;

/// <summary>EF Core DbContext，映射 4 张核心表：users / ship_projects / hull_schemes / hull_templates。</summary>
public class ApplicationDbContext : DbContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<ShipProject> ShipProjects => Set<ShipProject>();

    public DbSet<HullScheme> HullSchemes => Set<HullScheme>();

    public DbSet<HullTemplate> HullTemplates => Set<HullTemplate>();

    public DbSet<ReviewRecord> ReviewRecords => Set<ReviewRecord>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseSqlite(DbConfig.ConnectionString);
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Username).HasColumnName("username").IsRequired().HasMaxLength(64);
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
            e.Property(x => x.Role).HasColumnName("role").IsRequired().HasMaxLength(16);
            e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.Username).IsUnique();
        });

        modelBuilder.Entity<ShipProject>(e =>
        {
            e.ToTable("ship_projects");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ProjectCode).HasColumnName("project_code").IsRequired().HasMaxLength(64);
            e.Property(x => x.Name).HasColumnName("name").IsRequired().HasMaxLength(128);
            e.Property(x => x.ShipType).HasColumnName("ship_type").HasMaxLength(32);
            e.Property(x => x.DesignSpeed).HasColumnName("design_speed");
            e.Property(x => x.DesignerId).HasColumnName("designer_id");
            e.Property(x => x.ReviewerId).HasColumnName("reviewer_id");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(16);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.ProjectCode).IsUnique();

            e.HasOne(x => x.Designer)
                .WithMany()
                .HasForeignKey(x => x.DesignerId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasOne(x => x.Reviewer)
                .WithMany()
                .HasForeignKey(x => x.ReviewerId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<HullScheme>(e =>
        {
            e.ToTable("hull_schemes");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.ProjectId).HasColumnName("project_id");
            e.Property(x => x.VersionTag).HasColumnName("version_tag").IsRequired().HasMaxLength(32);
            e.Property(x => x.SchemeName).HasColumnName("scheme_name").IsRequired().HasMaxLength(128);
            e.Property(x => x.ParamsJson).HasColumnName("params_json").IsRequired();
            e.Property(x => x.HydroSummaryJson).HasColumnName("hydro_summary_json");
            e.Property(x => x.HydroCurvesJson).HasColumnName("hydro_curves_json");
            e.Property(x => x.ChangeNote).HasColumnName("change_note");
            e.Property(x => x.CreatorId).HasColumnName("creator_id");
            e.Property(x => x.ReviewStatus).HasColumnName("review_status")
                .IsRequired().HasMaxLength(16).HasDefaultValue(ReviewStatus.Draft);
            e.Property(x => x.SubmittedAt).HasColumnName("submitted_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            e.HasOne(x => x.Project)
                .WithMany(p => p.Schemes)
                .HasForeignKey(x => x.ProjectId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Creator)
                .WithMany()
                .HasForeignKey(x => x.CreatorId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<HullTemplate>(e =>
        {
            e.ToTable("hull_templates");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TemplateName).HasColumnName("template_name").IsRequired().HasMaxLength(64);
            e.Property(x => x.ShipType).HasColumnName("ship_type").HasMaxLength(32);
            e.Property(x => x.ParamsJson).HasColumnName("params_json").IsRequired();
            e.HasIndex(x => x.TemplateName).IsUnique();
        });

        modelBuilder.Entity<ReviewRecord>(e =>
        {
            e.ToTable("review_records");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.SchemeId).HasColumnName("scheme_id");
            e.Property(x => x.ReviewerId).HasColumnName("reviewer_id");
            e.Property(x => x.Decision).HasColumnName("decision").IsRequired().HasMaxLength(16);
            e.Property(x => x.Comment).HasColumnName("comment").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.SchemeId);

            e.HasOne(x => x.Scheme)
                .WithMany(s => s.ReviewRecords)
                .HasForeignKey(x => x.SchemeId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.Reviewer)
                .WithMany()
                .HasForeignKey(x => x.ReviewerId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
