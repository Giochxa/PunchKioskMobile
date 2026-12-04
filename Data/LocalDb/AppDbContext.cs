using Microsoft.EntityFrameworkCore;
using PunchKioskMobile.Models;

namespace PunchKioskMobile.Data.LocalDb
{
    public class AppDbContext : DbContext
    {
        public DbSet<Employee> Employees => Set<Employee>();
        public DbSet<PunchRecord> PunchRecords => Set<PunchRecord>();

        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
            // Ensure DB exists when first loaded (safe, idempotent)
            Database.EnsureCreated();
            EnsureEmployeeColumns();
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Unique employee ID
            modelBuilder.Entity<Employee>()
                .HasIndex(e => e.UniqueId)
                .IsUnique();

            // One-to-many: Employee → PunchRecords (NO CASCADE DELETE!)
            modelBuilder.Entity<PunchRecord>()
                .HasOne(p => p.Employee)
                .WithMany()
                .HasForeignKey(p => p.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // Optional: add timestamps if needed for sorting
            modelBuilder.Entity<PunchRecord>()
                .Property(p => p.PunchTime)
                .HasColumnType("datetime")
                .HasConversion(
            v => v,
            v => DateTime.SpecifyKind(v, DateTimeKind.Utc)
        );
        }

        private void EnsureEmployeeColumns()
        {
            try
            {
                AddColumnIfMissing("BirthDate", "TEXT");
                AddColumnIfMissing("KioskNote", "TEXT");
                AddColumnIfMissing("KioskNoteValidFrom", "TEXT");
                AddColumnIfMissing("KioskNoteValidTo", "TEXT");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[AppDbContext] Employee schema upgrade failed: {ex.Message}");
            }
        }

        private void AddColumnIfMissing(string columnName, string columnType)
        {
            var connection = Database.GetDbConnection();
            var shouldClose = connection.State != System.Data.ConnectionState.Open;

            if (shouldClose)
                connection.Open();

            try
            {
                using var check = connection.CreateCommand();
                check.CommandText = "PRAGMA table_info(Employees)";

                var exists = false;
                using (var reader = check.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }
                }

                if (!exists)
                {
                    using var alter = connection.CreateCommand();
                    alter.CommandText = $"ALTER TABLE Employees ADD COLUMN {columnName} {columnType}";
                    alter.ExecuteNonQuery();
                }
            }
            finally
            {
                if (shouldClose)
                    connection.Close();
            }
        }
    }
}
