using System.ComponentModel.DataAnnotations;

namespace CampusCare.Models
{
    public class Referral
    {
        public int Id { get; set; }

        public int ReportId { get; set; }

        public Report? Report { get; set; }

        [Required]
        [StringLength(150)]
        public string OfficeName { get; set; } = string.Empty;

        public DateTime DateReferred { get; set; } = DateTime.UtcNow;

        [StringLength(100)]
        public string? ReferenceNumber { get; set; }

        public string? Notes { get; set; }

        [StringLength(50)]
        public string ReferralStatus { get; set; } = "Sent";
    }
}
