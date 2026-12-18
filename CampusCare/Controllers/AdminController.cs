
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
            {
                return View(model);
            }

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

            var verificationResult = _hasher.VerifyHashedPassword(
                admin,
                admin.PasswordHash,
                model.Password
            );

            if (verificationResult == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid email or password.");

                return View(model);
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, admin.Id.ToString()),
                new Claim(ClaimTypes.Name, admin.Email),
                new Claim(ClaimTypes.Role, "Admin")
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme
            );

            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = model.RememberMe
                }
            );

            if (!string.IsNullOrEmpty(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Dashboard");
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Dashboard(string tab = "all")
        {
            var allReports = await _context.Reports
                .Include(r => r.Category)
                .AsNoTracking()
                .ToListAsync();

            bool IsAssessed(Report r)
            {
                return !string.IsNullOrWhiteSpace(r.Severity)
                    && !string.IsNullOrWhiteSpace(r.Priority);
            }

            int Rank(string? value) => value?.ToLowerInvariant() switch
            {
                "high" => 3,
                "medium" => 2,
                "low" => 1,
                _ => 0
            };

            var pendingAssessments = allReports
                .Where(r => !IsAssessed(r))
                .OrderBy(r => r.DateSubmitted)
                .ToList();

            // Includes completed reports in the summary count.
            var allAssessed = allReports
                .Where(IsAssessed)
                .ToList();

            // The Assessed tab excludes completed reports because
            // completed reports have their own tab.
            var assessedReports = allReports
                .Where(r => IsAssessed(r) &&
                            !string.Equals(r.Status, "Completed",
                                StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(r => Rank(r.Severity))
                .ThenByDescending(r => Rank(r.Priority))
                .ThenBy(r => r.DateSubmitted)
                .ToList();

            var completedReports = allReports
                .Where(r => string.Equals(r.Status, "Completed",
                    StringComparison.OrdinalIgnoreCase))
                .OrderBy(r => r.DateSubmitted)
                .ToList();

            var selectedReports = tab.ToLowerInvariant() switch
            {
                "pending" => pendingAssessments,
                "assessed" => assessedReports,
                "done" => completedReports,
                _ => allReports.OrderBy(r => r.DateSubmitted).ToList()
            };

            var model = new AdminDashboardViewModel
            {
                TotalReports = allReports.Count,
                PendingAssessments = pendingAssessments.Count,
                AssessedReports = allAssessed.Count,
                CompletedReports = completedReports.Count,
                ActiveTab = tab,

                Reports = selectedReports.Select(r =>
                    new AdminReportItemViewModel
                    {
                        Id = r.Id,
                        ReportNumber = r.ReportNumber,
                        StudentName = $"{r.FirstName} {r.LastName}",
                        Category = r.Category?.Name ?? "Uncategorized",
                        Location = r.Location,
                        Severity = r.Severity ?? "Not Assessed",
                        Priority = r.Priority ?? "Not Assessed",
                        Status = IsAssessed(r)
                            ? r.Status
                            : "Not Assessed",
                        DateSubmitted = r.DateSubmitted
                    }).ToList()
            };

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAssessment(
    int id, string field, string value, string tab = "all")
        {
            var report = await _context.Reports.FindAsync(id);

            if (report == null)
                return NotFound();

            if (string.Equals(report.Status, "Completed",
                StringComparison.OrdinalIgnoreCase))
                return BadRequest("Completed reports cannot be reassessed.");

            if (value != "Low" && value != "Medium" && value != "High")
                return BadRequest("Invalid assessment value.");

            if (field.Equals("Severity", StringComparison.OrdinalIgnoreCase))
            {
                report.Severity = value;
            }
            else if (field.Equals("Priority", StringComparison.OrdinalIgnoreCase))
            {
                report.Priority = value;
            }
            else
            {
                return BadRequest("Invalid assessment field.");
            }

            bool fullyAssessed =
                !string.IsNullOrWhiteSpace(report.Severity) &&
                !string.IsNullOrWhiteSpace(report.Priority);

            report.Status = fullyAssessed ? "Pending" : "Not Assessed";

            _context.ReportStatusHistory.Add(new ReportStatusHistory
            {
                ReportId = report.Id,
                Status = report.Status,
                Remarks = $"{field} assessed as {value}.",
                DateChanged = DateTime.UtcNow,
                ChangedBy = User.Identity?.Name
            });

            await _context.SaveChangesAsync();

            return RedirectToAction("Dashboard", new { tab });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveStatus(
    int id, string status, string tab = "all")
        {
            var report = await _context.Reports.FindAsync(id);

            if (report == null)
                return NotFound();

            if (string.IsNullOrWhiteSpace(report.Severity) ||
                string.IsNullOrWhiteSpace(report.Priority))
            {
                return BadRequest("Assess Severity and Priority first.");
            }

            if (string.Equals(report.Status, "Completed",
                StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest("Completed reports cannot be changed.");
            }

            if (status != "Pending" && status != "Completed")
                return BadRequest("Invalid status.");

            report.Status = status;

            _context.ReportStatusHistory.Add(new ReportStatusHistory
            {
                ReportId = report.Id,
                Status = report.Status,
                Remarks = $"Report status changed to {status}.",
                DateChanged = DateTime.UtcNow,
                ChangedBy = User.Identity?.Name
            });

            await _context.SaveChangesAsync();

            return RedirectToAction("Dashboard", new { tab });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme
            );

            return RedirectToAction("Login");
        }
    }
}
