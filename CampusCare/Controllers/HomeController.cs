
using CampusCare.Data;
using CampusCare.Models;
using CampusCare.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace CampusCare.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> TrackConcern(string? reportId)
        {
            var model = new TrackConcernViewModel();

            if (string.IsNullOrWhiteSpace(reportId))
                return View(model);

            reportId = reportId.Trim();

            var report = await _context.Reports
                .Include(r => r.Category)
                .Include(r => r.StatusHistory)
                .FirstOrDefaultAsync(r => r.ReportNumber == reportId);

            if (report == null)
            {
                model.ReportNumber = reportId;

                ViewBag.ErrorMessage =
                    "Report not found. Please check your Report ID.";

                return View(model);
            }

            var history = report.StatusHistory
                .OrderBy(h => h.DateChanged)
                .ToList();

            model.ReportFound = true;
            model.ReportNumber = report.ReportNumber;
            model.DateSubmitted = report.DateSubmitted;
            model.Category = report.Category?.Name ?? "Uncategorized";
            model.Severity = report.Severity ?? "Not Assessed";
            model.Priority = report.Priority ?? "Not Assessed";

            bool fullyAssessed =
                !string.IsNullOrWhiteSpace(report.Severity) &&
                !string.IsNullOrWhiteSpace(report.Priority);

            model.Status = fullyAssessed
                ? report.Status
                : "Not Assessed";
            model.StatusHistory = history;
            model.LatestRemarks = history.LastOrDefault()?.Remarks;
            model.CurrentStep = GetCurrentStep(report.Status);

            return View(model);
        }

        private static int GetCurrentStep(string status)
        {
            return status.Trim().ToLowerInvariant() switch
            {
                "not assessed" => 1,
                "submitted" => 1,
                "pending" => 2,
                "under assessment" => 2,
                "assessed" => 3,
                "completed" => 4,
                "closed" => 4,
                _ => 1
            };
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id
                    ?? HttpContext.TraceIdentifier
            });
        }
    }
}
