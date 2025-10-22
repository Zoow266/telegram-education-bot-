using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TelegramBot.Models
{
    [Table("reminders")]
    public class Reminder
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("user_id")]
        public int UserId { get; set; }

        [Column("title")]
        public string Title { get; set; } = string.Empty;

        [Column("description")]
        public string? Description { get; set; }

        [Column("reminder_time")]
        public DateTime ReminderTime { get; set; }

        [Column("reminder_type")]
        public string Type { get; set; } = "Custom";

        [Column("related_id")]
        public int? RelatedId { get; set; } // ID связанного объекта (занятие, дедлайн)

        [Column("is_sent")]
        public bool IsSent { get; set; } = false;

        [Column("file_path")]
        public string? FilePath { get; set; }

        [Column("file_name")]
        public string? FileName { get; set; }

        [Column("file_type")]
        public string? FileType { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        [ForeignKey("UserId")]
        public virtual User User { get; set; } = null!;
    }

    public enum ReminderType
    {
        Lesson = 0,
        Deadline = 1,
        Custom = 2
    }
}
