using System.ComponentModel.DataAnnotations;

namespace CampusCare.Models
{
    public class Report
    {
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string ReportNumber { get; set; } = string.Empty;

        public string? StudentNumber { get; set; }

        [Required]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        public int CategoryId { get; set; }

        public ReportCategory? Category { get; set; }

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        public string Location { get; set; } = string.Empty;

        public string? PhotoPath { get; set; }

        public DateTime DateSubmitted { get; set; } = DateTime.Now;

        public string Status { get; set; } = "Submitted";

        public ICollection<ReportStatusHistory> StatusHistory { get; set; }
            = new List<ReportStatusHistory>();

        public ICollection<Referral> Referrals { get; set; }
            = new List<Referral>();

        [StringLength(20)]
        public string? Severity { get; set; }

        [StringLength(20)]
        public string? Priority { get; set; }
    }
}
