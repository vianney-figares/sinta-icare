
using CampusCare.Models;

namespace CampusCare.ViewModels
{
    public class TrackConcernViewModel
    {
        public string ReportNumber { get; set; } = "";

        public DateTime DateSubmitted { get; set; }

        public string Category { get; set; } = "";

        public string Severity { get; set; } = "Assessing";

        public string Priority { get; set; } = "Assessing";

        public string Status { get; set; } = "";

        public string? LatestRemarks { get; set; }

        public int CurrentStep { get; set; }

        public bool ReportFound { get; set; }

        public List<ReportStatusHistory> StatusHistory { get; set; } = new();
    }
}
