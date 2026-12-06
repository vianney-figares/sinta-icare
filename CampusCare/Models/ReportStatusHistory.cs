using System.ComponentModel.DataAnnotations;

namespace CampusCare.Models
{
    public class ReportStatusHistory
    {
        public int Id { get; set; }

        public int ReportId { get; set; }

        public Report? Report { get; set; }

        [Required]
        [StringLength(50)]
        public string Status { get; set; } = string.Empty;

        public string? Remarks { get; set; }

        public DateTime DateChanged { get; set; } = DateTime.UtcNow;

        public string? ChangedBy { get; set; }
    }
}
