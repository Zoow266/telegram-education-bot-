using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TelegramBot.Models
{
    [Table("materials")]
    public class Material
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Column("title")]
        public string Title { get; set; } = string.Empty;

        [Column("description")]
        public string? Description { get; set; }

        [Column("file_path")]
        public string FilePath { get; set; } = string.Empty;

        [Column("file_name")]
        public string FileName { get; set; } = string.Empty;

        [Column("file_size")]
        public long FileSize { get; set; }

        [Column("mime_type")]
        public string MimeType { get; set; } = string.Empty;

        [Column("subject")]
        public string? Subject { get; set; }

        [Column("uploaded_by")]
        public int UploadedBy { get; set; }

        [Column("user_id")]
        public int UserId { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        // Navigation properties
        [ForeignKey("UploadedBy")]
        public virtual User Uploader { get; set; } = null!;
    }
}
