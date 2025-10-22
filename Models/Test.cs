using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TelegramBot.Models
{
    [Table("tests")]
    public class Test
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("title")]
        public string Title { get; set; } = string.Empty;

        [Column("description")]
        public string? Description { get; set; }

        [Column("material_id")]
        public int? MaterialId { get; set; }

        [Column("subject")]
        public string? Subject { get; set; }

        [Column("created_by")]
        public int CreatedBy { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        [Column("question_count")]
        public int QuestionCount { get; set; } = 10;

        [Column("question_types")]
        public string QuestionTypes { get; set; } = "MultipleChoice,TrueFalse";

        [Column("time_limit_minutes")]
        public int? TimeLimitMinutes { get; set; }

        [Column("passing_score")]
        public int PassingScore { get; set; } = 70;

        // Navigation properties
        [ForeignKey("MaterialId")]
        public virtual Material? Material { get; set; }

        [ForeignKey("CreatedBy")]
        public virtual User Creator { get; set; } = null!;

        public virtual ICollection<TestQuestion> Questions { get; set; } = new List<TestQuestion>();
        public virtual ICollection<TestResult> Results { get; set; } = new List<TestResult>();
    }

    [Table("test_questions")]
    public class TestQuestion
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("test_id")]
        public int TestId { get; set; }

        [Column("question_text")]
        public string QuestionText { get; set; } = string.Empty;

        [Column("question_type")]
        public string Type { get; set; } = "MultipleChoice";

        [Column("correct_answer")]
        public string? CorrectAnswer { get; set; }

        [Column("points")]
        public int Points { get; set; } = 1;

        [Column("order_index")]
        public int OrderIndex { get; set; }

        // Navigation properties
        [ForeignKey("TestId")]
        public virtual Test Test { get; set; } = null!;

        public virtual ICollection<TestAnswer> Answers { get; set; } = new List<TestAnswer>();
    }

    [Table("test_answers")]
    public class TestAnswer
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("question_id")]
        public int QuestionId { get; set; }

        [Column("answer_text")]
        public string AnswerText { get; set; } = string.Empty;

        [Column("is_correct")]
        public bool IsCorrect { get; set; }

        [Column("order_index")]
        public int OrderIndex { get; set; }

        // Navigation properties
        [ForeignKey("QuestionId")]
        public virtual TestQuestion Question { get; set; } = null!;
    }

    [Table("test_results")]
    public class TestResult
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("test_id")]
        public int TestId { get; set; }

        [Column("user_id")]
        public int UserId { get; set; }

        [Column("score")]
        public int Score { get; set; }

        [Column("total_points")]
        public int TotalPoints { get; set; }

        [Column("percentage")]
        public decimal Percentage { get; set; }

        [Column("completed_at")]
        public DateTime CompletedAt { get; set; } = DateTime.UtcNow;

        [Column("grade")]
        public string? Grade { get; set; } // A, B, C, D, F

        [Column("is_passed")]
        public bool IsPassed { get; set; }

        [Column("time_taken_minutes")]
        public int? TimeTakenMinutes { get; set; }

        // Navigation properties
        [ForeignKey("TestId")]
        public virtual Test Test { get; set; } = null!;

        [ForeignKey("UserId")]
        public virtual User User { get; set; } = null!;
    }

    public enum QuestionType
    {
        MultipleChoice = 0,
        TrueFalse = 1,
        OpenEnded = 2
    }
}
