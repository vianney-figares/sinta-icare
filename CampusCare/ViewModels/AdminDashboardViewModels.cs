
using System;
using System.Collections.Generic;

namespace CampusCare.ViewModels
{
    public class AdminDashboardViewModel
    {
        // Dashboard Summary Cards
        public int TotalReports { get; set; }

        public int SubmittedReports { get; set; }

        public int PendingCompletionReports { get; set; }

        public int ClosedReports { get; set; }

        // Search and Filter
        public string ActiveTab { get; set; } = "all";

        public string Search { get; set; } = string.Empty;

        // Reports displayed in the dashboard table
        public List<AdminReportItemViewModel> Reports { get; set; }
            = new List<AdminReportItemViewModel>();
    }

    public class AdminReportItemViewModel
    {
        // Report Information
        public int Id { get; set; }

        public string ReportNumber { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Location { get; set; } = string.Empty;

        public DateTime DateSubmitted { get; set; }

        // Assessment Information
        public string Severity { get; set; } = "Not Yet Assessed";

        public string Priority { get; set; } = "Not Yet Assessed";

        // Report Status
        public string Status { get; set; } = "Submitted";
    }
}
