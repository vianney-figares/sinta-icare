namespace CampusCare.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalReports { get; set; }

        public int PendingAssessments { get; set; }

        public int AssessedReports { get; set; }

        public int CompletedReports { get; set; }

        public string ActiveTab { get; set; } = "all";

        public List<AdminReportItemViewModel> Reports { get; set; } = new();
    }

    public class AdminReportItemViewModel
    {
        public int Id { get; set; }

        public string ReportNumber { get; set; } = "";

        public string StudentName { get; set; } = "";

        public string Category { get; set; } = "";

        public string Location { get; set; } = "";

        public string Severity { get; set; } = "Not Assessed";

        public string Priority { get; set; } = "Not Assessed";

        public string Status { get; set; } = "Not Assessed";

        public DateTime DateSubmitted { get; set; }
    }
}