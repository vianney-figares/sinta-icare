
namespace CampusCare.ViewModels
{
    public class AdminDashboardViewModel
    {
        // Dashboard summary
        public int TotalReports { get; set; }

        public int SubmittedReports { get; set; }

        public int InProgressReports { get; set; }

        public int ResolvedReports { get; set; }

        // Recent reports table
        public List<RecentReportViewModel> RecentReports { get; set; }
            = new List<RecentReportViewModel>();
    }

    public class RecentReportViewModel
    {
        public string ReportNumber { get; set; } = string.Empty;

        public string StudentName { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Location { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;

        public DateTime DateSubmitted { get; set; }
    }
}
