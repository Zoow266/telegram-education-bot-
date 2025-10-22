using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TelegramBot.Models
{
    [Table("schedules")]
    public class Schedule
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("title")]
        public string Title { get; set; } = string.Empty;

        [Column("description")]
        public string? Description { get; set; }

        [Column("start_time")]
        public DateTime StartTime { get; set; }

        [Column("end_time")]
        public DateTime EndTime { get; set; }

        [Column("subject")]
        public string? Subject { get; set; }

        [Column("location")]
        public string? Location { get; set; }

        [Column("teacher_id")]
        public int? TeacherId { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("is_recurring")]
        public bool IsRecurring { get; set; } = false;

        [Column("recurring_pattern")]
        public string? RecurringPattern { get; set; } // "daily", "weekly", "monthly"

        // Navigation properties
        [ForeignKey("TeacherId")]
        public virtual User? Teacher { get; set; }
    }
}
