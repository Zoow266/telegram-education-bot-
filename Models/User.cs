using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TelegramBot.Models
{
    [Table("users")]
    public class User
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("telegram_id")]
        public long TelegramId { get; set; }

        [Column("username")]
        public string? Username { get; set; }

        [Column("first_name")]
        public string? FirstName { get; set; }

        [Column("last_name")]
        public string? LastName { get; set; }

        [Column("role")]
        public string Role { get; set; } = "Student";

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        [Column("current_state")]
        public string? CurrentState { get; set; }

        [Column("state_data")]
        public string? StateData { get; set; }

        // Navigation properties
        public virtual ICollection<TestResult> TestResults { get; set; } = new List<TestResult>();
    }

    public enum UserRole
    {
        Student = 0,
        Teacher = 1,
        Admin = 2
    }
}
