using Microsoft.EntityFrameworkCore;
using TelegramBot.Models;

namespace TelegramBot.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Schedule> Schedules { get; set; }
        public DbSet<Reminder> Reminders { get; set; }
        public DbSet<Material> Materials { get; set; }
        public DbSet<Test> Tests { get; set; }
        public DbSet<TestQuestion> TestQuestions { get; set; }
        public DbSet<TestAnswer> TestAnswers { get; set; }
        public DbSet<TestResult> TestResults { get; set; }
        public DbSet<TestSession> TestSessions { get; set; }

        public async Task CreateTestSessionsTableAsync()
        {
            try
            {
                await Database.ExecuteSqlRawAsync(@"
                    CREATE TABLE IF NOT EXISTS `testsessions` (
                        `id` int NOT NULL AUTO_INCREMENT,
                        `user_id` int NOT NULL,
                        `test_id` int NOT NULL,
                        `current_question_index` int NOT NULL DEFAULT 0,
                        `answers_json` longtext NOT NULL DEFAULT '{}',
                        `started_at` datetime(6) NOT NULL,
                        `completed_at` datetime(6) NULL,
                        `is_completed` tinyint(1) NOT NULL DEFAULT 0,
                        PRIMARY KEY (`id`),
                        KEY `IX_TestSessions_UserId` (`user_id`),
                        KEY `IX_TestSessions_TestId` (`test_id`),
                        KEY `IX_TestSessions_UserId_TestId` (`user_id`, `test_id`)
                    )");
            }
            catch (Exception ex)
            {
                // Игнорируем ошибки, если таблица уже существует
                Console.WriteLine($"Warning: {ex.Message}");
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // User configuration
            modelBuilder.Entity<User>(entity =>
            {
                entity.HasIndex(e => e.TelegramId).IsUnique();
            });

            // Schedule configuration
            modelBuilder.Entity<Schedule>(entity =>
            {
                entity.HasOne(s => s.Teacher)
                      .WithMany()
                      .HasForeignKey(s => s.TeacherId)
                      .OnDelete(DeleteBehavior.SetNull);
            });

            // Reminder configuration
            modelBuilder.Entity<Reminder>(entity =>
            {
                entity.HasOne(r => r.User)
                      .WithMany()
                      .HasForeignKey(r => r.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Material configuration
            modelBuilder.Entity<Material>(entity =>
            {
                entity.HasOne(m => m.Uploader)
                      .WithMany()
                      .HasForeignKey(m => m.UploadedBy)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // Test configuration
            modelBuilder.Entity<Test>(entity =>
            {
                entity.HasOne(t => t.Material)
                      .WithMany()
                      .HasForeignKey(t => t.MaterialId)
                      .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(t => t.Creator)
                      .WithMany()
                      .HasForeignKey(t => t.CreatedBy)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // TestQuestion configuration
            modelBuilder.Entity<TestQuestion>(entity =>
            {
                entity.HasOne(q => q.Test)
                      .WithMany(t => t.Questions)
                      .HasForeignKey(q => q.TestId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // TestAnswer configuration
            modelBuilder.Entity<TestAnswer>(entity =>
            {
                entity.HasOne(a => a.Question)
                      .WithMany(q => q.Answers)
                      .HasForeignKey(a => a.QuestionId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // TestResult configuration
            modelBuilder.Entity<TestResult>(entity =>
            {
                entity.HasOne(r => r.Test)
                      .WithMany()
                      .HasForeignKey(r => r.TestId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(r => r.User)
                      .WithMany()
                      .HasForeignKey(r => r.UserId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            // TestSession configuration
            modelBuilder.Entity<TestSession>(entity =>
            {
                entity.HasOne(s => s.User)
                      .WithMany()
                      .HasForeignKey(s => s.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(s => s.Test)
                      .WithMany()
                      .HasForeignKey(s => s.TestId)
                      .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
