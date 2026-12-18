
using System.ComponentModel.DataAnnotations;

namespace CampusCare.Models
{
    public class ReportDraft
    {
        public int Id { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        public string? FirstName { get; set; }

        public string? LastName { get; set; }

        public string? StudentNumber { get; set; }

        public int? CategoryId { get; set; }

        public string? Description { get; set; }

        public string? Area { get; set; }

        public string? Floor { get; set; }

        public string? Wing { get; set; }

        public string? LibraryLocation { get; set; }

        public string? CampusArea { get; set; }

        public string? Landmark { get; set; }

        // Stores the uploaded photo paths as JSON.
        public string? PhotoPath { get; set; }

        public DateTime DateCreated { get; set; } = DateTime.UtcNow;

        public DateTime LastSaved { get; set; } = DateTime.UtcNow;
    }
}
