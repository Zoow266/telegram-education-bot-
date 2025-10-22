using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TelegramBot.Models
{
    public class TestSession
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("user_id")]
        public int UserId { get; set; }

        [Column("test_id")]
        public int TestId { get; set; }

        [Column("current_question_index")]
        public int CurrentQuestionIndex { get; set; } = 0;

        [Column("answers_json")]
        public string AnswersJson { get; set; } = "{}";

        [Column("started_at")]
        public DateTime StartedAt { get; set; } = DateTime.UtcNow;

        [Column("is_completed")]
        public bool IsCompleted { get; set; } = false;

        [Column("completed_at")]
        public DateTime? CompletedAt { get; set; }

        // Navigation properties
        [ForeignKey("UserId")]
        public virtual User User { get; set; } = null!;

        [ForeignKey("TestId")]
        public virtual Test Test { get; set; } = null!;
    }
}
