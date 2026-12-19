using Microsoft.EntityFrameworkCore;
using CampusCare.Models;

namespace CampusCare.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Report> Reports { get; set; }

        public DbSet<ReportCategory> ReportCategories { get; set; }

        public DbSet<ReportDraft> ReportDrafts { get; set; }

        public DbSet<ReportStatusHistory> ReportStatusHistory { get; set; }

        public DbSet<Referral> Referrals { get; set; }

        public DbSet<ReportDraft> ReportDrafts { get; set; }
       
        public DbSet<AdminAccount> AdminAccounts { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<AdminAccount>()
                .HasIndex(a => a.Email)
                .IsUnique();

            modelBuilder.Entity<ReportDraft>()
                .HasIndex(d => d.Email)
                .IsUnique();

            modelBuilder.Entity<ReportDraft>()
                .HasIndex(d => d.Email)
                .IsUnique();
        }
    }
}
