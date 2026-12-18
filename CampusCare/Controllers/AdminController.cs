
using CampusCare.Data;
using CampusCare.Models;
using CampusCare.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace CampusCare.Controllers
{
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPasswordHasher<AdminAccount> _hasher;

        public AdminController(
            ApplicationDbContext context,
            IPasswordHasher<AdminAccount> hasher)
        {
            _context = context;
            _hasher = hasher;
        }

        // ========================================
        // ADMIN LOGIN
        // ========================================

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            AdminLoginViewModel model,
            string? returnUrl = null)
        {
            if (!ModelState.IsValid)
                return View(model);

            var email = model.Email.Trim().ToLowerInvariant();

            var admin = await _context.AdminAccounts
                .FirstOrDefaultAsync(a => a.Email == email);

            if (admin == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid email or password.");

                return View(model);
            }

            var result = _hasher.VerifyHashedPassword(
                admin,
                admin.PasswordHash,
                model.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid email or password.");

                return View(model);
            }

            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    admin.Id.ToString()),

                new Claim(
                    ClaimTypes.Name,
                    admin.Email),

                new Claim(
                    ClaimTypes.Role,
                    "Admin")
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = model.RememberMe
                });

            if (!string.IsNullOrWhiteSpace(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Dashboard));
        }

        // ========================================
        // REPORTS OVERVIEW / ADMIN DASHBOARD
        // ========================================

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Dashboard(
            string? search,
            string tab = "all")
        {
            search = (search ?? string.Empty).Trim();

            tab = string.Equals(
                tab,
                "pending",
                StringComparison.OrdinalIgnoreCase)
                ? "pending"
                : "all";

            var allReports = await _context.Reports
                .Include(r => r.Category)
                .AsNoTracking()
                .OrderByDescending(r => r.DateSubmitted)
                .ToListAsync();

            // Check whether both Severity and Priority
            // have already been assessed.

            bool IsAssessed(Report report)
            {
                return !string.IsNullOrWhiteSpace(report.Severity)
                    &&
                    !string.IsNullOrWhiteSpace(report.Priority);
            }

            // ========================================
            // PENDING ONLY
            // Show ONLY reports with current status Pending.
            // ========================================

            var pendingOnlyReports = allReports
                .Where(r =>
                    string.Equals(
                        r.Status,
                        "Pending",
                        StringComparison.OrdinalIgnoreCase))
                .ToList();

            var selectedReports = tab == "pending"
                ? pendingOnlyReports
                : allReports;

            // ========================================
            // SEARCH REPORT ID OR LOCATION
            // ========================================

            if (!string.IsNullOrWhiteSpace(search))
            {
                selectedReports = selectedReports
                    .Where(r =>
                        (r.ReportNumber ?? "")
                            .Contains(
                                search,
                                StringComparison.OrdinalIgnoreCase)
                        ||
                        (r.Location ?? "")
                            .Contains(
                                search,
                                StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            // ========================================
            // DASHBOARD SUMMARY
            // ========================================

            var model = new AdminDashboardViewModel
            {
                // Total number of reports
                TotalReports = allReports.Count,

                // Reports without complete Severity and Priority
                SubmittedReports = allReports.Count(
                    r => !IsAssessed(r)),

                // Reports assessed and currently Pending
                PendingCompletionReports = allReports.Count(
                    r =>
                        IsAssessed(r) &&
                        string.Equals(
                            r.Status,
                            "Pending",
                            StringComparison.OrdinalIgnoreCase)),

                // Count Completed and Discarded reports only
                ClosedReports = allReports.Count(
                    r =>
                        string.Equals(
                            r.Status,
                            "Completed",
                            StringComparison.OrdinalIgnoreCase)
                        ||
                        string.Equals(
                            r.Status,
                            "Discarded",
                            StringComparison.OrdinalIgnoreCase)),

                ActiveTab = tab,

                Search = search,

                Reports = selectedReports.Select(r =>
                    new AdminReportItemViewModel
                    {
                        Id = r.Id,

                        ReportNumber = r.ReportNumber,

                        Category =
                            r.Category?.Name ?? "Uncategorized",

                        Location = r.Location,

                        Severity =
                            string.IsNullOrWhiteSpace(r.Severity)
                                ? "Not Yet Assessed"
                                : r.Severity,

                        Priority =
                            string.IsNullOrWhiteSpace(r.Priority)
                                ? "Not Yet Assessed"
                                : r.Priority,

                        Status = r.Status,

                        DateSubmitted = r.DateSubmitted

                    }).ToList()
            };

            return View(model);
        }

        // ========================================
        // REPORT DETAILS
        // ========================================

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var report = await _context.Reports
                .Include(r => r.Category)
                .Include(r => r.StatusHistory)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.Id == id);

            if (report == null)
                return NotFound();

            return View(report);
        }

        // ========================================
        // SAVE SEVERITY AND PRIORITY
        // Only editable from Report Details.
        // ========================================

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAssessment(
            int id,
            string severity,
            string priority)
        {
            var report = await _context.Reports
                .FirstOrDefaultAsync(r => r.Id == id);

            if (report == null)
                return NotFound();

            // Prevent reassessment of closed reports.

            if (IsFinalStatus(report.Status))
            {
                TempData["AdminError"] =
                    "This report is already Completed, Referred, or Discarded and cannot be reassessed.";

                return RedirectToAction(
                    nameof(Details),
                    new { id });
            }

            // Allowed assessment values.

            var allowedValues = new[]
            {
                "Not Yet Assessed",
                "Low",
                "Medium",
                "High"
            };

            string? NormalizeAssessment(string? input)
            {
                var value = (input ?? "").Trim();

                if (!allowedValues.Contains(
                    value,
                    StringComparer.OrdinalIgnoreCase))
                {
                    return null;
                }

                if (string.Equals(
                    value,
                    "Not Yet Assessed",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                return allowedValues.First(v =>
                    string.Equals(
                        v,
                        value,
                        StringComparison.OrdinalIgnoreCase));
            }

            var savedSeverity = NormalizeAssessment(severity);

            var savedPriority = NormalizeAssessment(priority);

            // Validate submitted values.

            if ((!string.Equals(
                    severity,
                    "Not Yet Assessed",
                    StringComparison.OrdinalIgnoreCase)
                    && savedSeverity == null)
                ||
                (!string.Equals(
                    priority,
                    "Not Yet Assessed",
                    StringComparison.OrdinalIgnoreCase)
                    && savedPriority == null))
            {
                return BadRequest(
                    "Invalid Severity or Priority value.");
            }

            // Save Severity and Priority.

            report.Severity = savedSeverity;

            report.Priority = savedPriority;

            // ========================================
            // AUTOMATIC STATUS
            // ========================================

            bool bothAssessed =
                !string.IsNullOrWhiteSpace(report.Severity)
                &&
                !string.IsNullOrWhiteSpace(report.Priority);

            string newStatus = bothAssessed
                ? "Pending"
                : "Submitted";

            // Update status when necessary.

            if (!string.Equals(
                report.Status,
                newStatus,
                StringComparison.OrdinalIgnoreCase))
            {
                report.Status = newStatus;

                AddStatusHistory(
                    report,
                    newStatus,
                    bothAssessed
                        ? "Severity and Priority have both been assessed."
                        : "Report is awaiting assessment of both Severity and Priority.");
            }

            await _context.SaveChangesAsync();

            TempData["AdminMessage"] =
                "Report assessment updated successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id });
        }

        // ========================================
        // SAVE REPORT STATUS
        // Allowed manual statuses:
        // Completed, Referred, Discarded
        // ========================================

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveStatus(
            int id,
            string status,
            string? remarks)
        {
            var report = await _context.Reports
                .FirstOrDefaultAsync(r => r.Id == id);

            if (report == null)
                return NotFound();

            var requestedStatus = (status ?? "").Trim();

            // Only these three statuses can be selected manually.

            var allowedStatuses = new[]
            {
                "Completed",
                "Referred",
                "Discarded"
            };

            var validStatus = allowedStatuses.FirstOrDefault(s =>
                string.Equals(
                    s,
                    requestedStatus,
                    StringComparison.OrdinalIgnoreCase));

            if (validStatus == null)
            {
                return BadRequest(
                    "Invalid report status.");
            }

            // Both assessments must be completed first.

            if (string.IsNullOrWhiteSpace(report.Severity) ||
                string.IsNullOrWhiteSpace(report.Priority))
            {
                TempData["AdminError"] =
                    "Assess both Severity and Priority before updating the report status.";

                return RedirectToAction(
                    nameof(Details),
                    new { id });
            }

            // Prevent changing an already closed report.

            if (IsFinalStatus(report.Status))
            {
                TempData["AdminError"] =
                    "This report has already been Completed, Referred, or Discarded.";

                return RedirectToAction(
                    nameof(Details),
                    new { id });
            }

            // Save new status.

            report.Status = validStatus;

            // Save admin remarks and status history.

            string historyRemarks =
                string.IsNullOrWhiteSpace(remarks)
                    ? $"Report status changed to {validStatus}."
                    : remarks.Trim();

            AddStatusHistory(
                report,
                validStatus,
                historyRemarks);

            await _context.SaveChangesAsync();

            TempData["AdminMessage"] =
                "Report status updated successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id });
        }

        // ========================================
        // CHECK FINAL / CLOSED STATUS
        // ========================================

        private bool IsFinalStatus(string? status)
        {
            return string.Equals(
                       status,
                       "Completed",
                       StringComparison.OrdinalIgnoreCase)
                   ||
                   string.Equals(
                       status,
                       "Referred",
                       StringComparison.OrdinalIgnoreCase)
                   ||
                   string.Equals(
                       status,
                       "Discarded",
                       StringComparison.OrdinalIgnoreCase);
        }

        // ========================================
        // STATUS HISTORY HELPER
        // ========================================

        private void AddStatusHistory(
            Report report,
            string status,
            string remarks)
        {
            _context.ReportStatusHistory.Add(
                new ReportStatusHistory
                {
                    ReportId = report.Id,

                    Status = status,

                    Remarks = remarks,

                    DateChanged = DateTime.UtcNow,

                    ChangedBy = User.Identity?.Name
                });
        }

        // ========================================
        // ADMIN LOGOUT
        // ========================================

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction(nameof(Login));
        }
    }
}
