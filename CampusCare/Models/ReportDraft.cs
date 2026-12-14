
using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CampusCare.Models
{
    [Index(nameof(Email), IsUnique = true)]
    public class ReportDraft
    {
        public int Id { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        // Stores the unfinished report information as JSON.
        [Required]
        public string FormDataJson { get; set; } = string.Empty;

        // Stores the paths of temporarily uploaded photos.
        public string? PhotoPathsJson { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
