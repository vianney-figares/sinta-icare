
using System.ComponentModel.DataAnnotations;

namespace CampusCare.Models
{
    public class ReportDraft
    {
        public int Id { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        // Stores the student's form answers as JSON.
        public string? FormDataJson { get; set; }

        // Stores uploaded photo paths as JSON.
        public string? PhotoPathsJson { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
