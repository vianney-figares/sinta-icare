using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using CampusCare.Data;
using CampusCare.Models;
using CampusCare.Services;
using CampusCare.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CampusCare.Controllers
{
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ILogger<ReportsController> _logger;

        // Email verification settings
        private const string OtpSessionKey = "PendingOtp";
        private const string VerifiedEmailSessionKey = "VerifiedEmail";
        private const int CodeLifetimeMinutes = 10;
        private const int ResendCooldownSeconds = 60;
        private const int MaxAttempts = 5;

        // What we keep in the session while the user is verifying
        private record PendingOtp(string Email, string Code, DateTime ExpiresUtc, DateTime SentUtc, int Attempts);

        public ReportsController(
            ApplicationDbContext context,
            IEmailService emailService,
            ILogger<ReportsController> logger)
        {
            _context = context;
            _emailService = emailService;
            _logger = logger;
        }

        // ========================================
        // STEP 1: EMAIL VERIFICATION PAGE
        // ========================================

        [HttpGet]
        public IActionResult Verify()
        {
            return View();
        }

        // Called by JavaScript when "Send verification code" (or "Resend code") is clicked
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendCode(string? email)
        {
            email = (email ?? string.Empty).Trim();

            if (email.Length == 0 || !new EmailAddressAttribute().IsValid(email))
            {
                return BadRequest(new { field = "email", message = "Please enter a valid email address." });
            }

            // Stop people from spamming the send button
            var existing = GetPendingOtp();
            if (existing != null)
            {
                var secondsSinceSent = (DateTime.UtcNow - existing.SentUtc).TotalSeconds;
                if (secondsSinceSent < ResendCooldownSeconds)
                {
                    var wait = (int)Math.Ceiling(ResendCooldownSeconds - secondsSinceSent);
                    return BadRequest(new
                    {
                        field = "email",
                        message = $"Please wait {wait} seconds before requesting a new code.",
                        retryAfter = wait
                    });
                }
            }

            // Random 6-digit code, e.g. "048213"
            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

            try
            {
                await _emailService.SendAsync(
                    email,
                    "Your CampusCare verification code",
                    $"Your CampusCare verification code is: {code}\n\n" +
                    $"This code expires in {CodeLifetimeMinutes} minutes. " +
                    "If you did not request this, you can ignore this email.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send verification code to {Email}", email);
                return StatusCode(500, new { field = "email", message = "We couldn't send the code right now. Please try again." });
            }

            SavePendingOtp(new PendingOtp(
                email,
                code,
                DateTime.UtcNow.AddMinutes(CodeLifetimeMinutes),
                DateTime.UtcNow,
                0));

            return Ok(new
            {
                message = $"We sent a 6-digit code to {email}.",
                cooldown = ResendCooldownSeconds
            });
        }

        // Called by JavaScript when "Start reporting" is clicked
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ConfirmCode(string? email, string? code)
        {
            email = (email ?? string.Empty).Trim();
            code = (code ?? string.Empty).Trim();

            var pending = GetPendingOtp();

            if (pending == null || !string.Equals(pending.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { field = "code", message = "Please request a verification code first.", requestNew = true });
            }

            if (DateTime.UtcNow > pending.ExpiresUtc)
            {
                HttpContext.Session.Remove(OtpSessionKey);
                return BadRequest(new { field = "code", message = "This code has expired. Please request a new one.", requestNew = true });
            }

            if (pending.Attempts >= MaxAttempts)
            {
                HttpContext.Session.Remove(OtpSessionKey);
                return BadRequest(new { field = "code", message = "Too many incorrect attempts. Please request a new code.", requestNew = true });
            }

            if (code != pending.Code)
            {
                SavePendingOtp(pending with { Attempts = pending.Attempts + 1 });
                return BadRequest(new { field = "code", message = "Incorrect code. Please try again." });
            }

            // Success: forget the code, remember the verified email
            HttpContext.Session.Remove(OtpSessionKey);
            HttpContext.Session.SetString(VerifiedEmailSessionKey, pending.Email);

            return Ok(new { redirectUrl = Url.Action(nameof(Start)) });
        }

        // ========================================
        // STEP 2: REPORTING PAGE (placeholder for now)
        // ========================================

        [HttpGet]
        public IActionResult Start()
        {
            var email = HttpContext.Session.GetString(VerifiedEmailSessionKey);

            if (string.IsNullOrEmpty(email))
            {
                return RedirectToAction(nameof(Verify));
            }

            var model = new ReportSubmissionViewModel
            {
                Email = email
            };

            LoadCategories(model);

            ViewBag.Email = email;

            return View(model);
        }


        // ========================================
        // DRAFT MANAGEMENT: AUTO-SAVE
        // ========================================

        public class SaveDraftRequest
        {
            public string? Area { get; set; }
            public string? Floor { get; set; }
            public string? Wing { get; set; }
            public string? LibraryLocation { get; set; }
            public string? CampusArea { get; set; }
            public string? Landmark { get; set; }
            public int CategoryId { get; set; }
            public string? Description { get; set; }
            public string? FirstName { get; set; }
            public string? LastName { get; set; }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AutoSaveDraft(
            [FromBody] SaveDraftRequest request)
        {
            // Get the verified email from the session.
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrEmpty(email))
            {
                return Unauthorized(new
                {
                    success = false,
                    message = "Your session has expired. Please verify your email again."
                });
            }

            try
            {
                // Prepare the report information.
                var formData = new
                {
                    request.Area,
                    request.Floor,
                    request.Wing,
                    request.LibraryLocation,
                    request.CampusArea,
                    request.Landmark,
                    request.CategoryId,
                    request.Description,
                    request.FirstName,
                    request.LastName
                };

                var json = JsonSerializer.Serialize(formData);

                // Check whether this user already has a draft.
                var draft = await _context.ReportDrafts
                    .FirstOrDefaultAsync(d => d.Email == email);

                if (draft == null)
                {
                    // Create a new draft.
                    draft = new ReportDraft
                    {
                        Email = email,
                        FormDataJson = json,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };

                    _context.ReportDrafts.Add(draft);
                }
                else
                {
                    // Update the existing draft.
                    draft.FormDataJson = json;
                    draft.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync();

                return Ok(new
                {
                    success = true,
                    message = "Draft saved successfully.",
                    savedAt = draft.UpdatedAt
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to auto-save draft for {Email}", email);

                return StatusCode(500, new
                {
                    success = false,
                    message = "Unable to save your draft. Please try again."
                });
            }
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Start(ReportSubmissionViewModel model)
        {
            var email = HttpContext.Session.GetString(VerifiedEmailSessionKey);

            if (string.IsNullOrEmpty(email))
            {
                return RedirectToAction(nameof(Verify));
            }

            // Always use the email verified through the session.
            model.Email = email;
            ModelState.Remove(nameof(model.Email));

            // Build the location based on the selected area.
            var locationParts = new List<string>();

            if (string.IsNullOrWhiteSpace(model.Area))
            {
                ModelState.AddModelError(nameof(model.Area), "Please select an area.");
            }
            else
            {
                locationParts.Add(model.Area);

                switch (model.Area)
                {
                    case "Main Academic Building":
                        if (string.IsNullOrWhiteSpace(model.Floor))
                            ModelState.AddModelError(nameof(model.Floor), "Please select a floor.");

                        if (string.IsNullOrWhiteSpace(model.Wing))
                            ModelState.AddModelError(nameof(model.Wing), "Please select a wing.");

                        if (!string.IsNullOrWhiteSpace(model.Floor))
                            locationParts.Add(model.Floor);

                        if (!string.IsNullOrWhiteSpace(model.Wing))
                            locationParts.Add(model.Wing);

                        break;

                    case "Ninoy Aquino Library":
                        if (string.IsNullOrWhiteSpace(model.LibraryLocation))
                            ModelState.AddModelError(nameof(model.LibraryLocation), "Please select a library location.");

                        if (!string.IsNullOrWhiteSpace(model.LibraryLocation))
                            locationParts.Add(model.LibraryLocation);

                        break;

                    case "Campus Grounds and Outdoor Areas":
                        if (string.IsNullOrWhiteSpace(model.CampusArea))
                            ModelState.AddModelError(nameof(model.CampusArea), "Please select a campus area.");

                        if (!string.IsNullOrWhiteSpace(model.CampusArea))
                            locationParts.Add(model.CampusArea);

                        break;

                    case "Charlie del Rosario Building":
                    case "Tahanan ng Alumni":
                        break;

                    default:
                        ModelState.AddModelError(nameof(model.Area), "Please select a valid area.");
                        break;
                }
            }

            // Landmark is optional for every area.
            if (!string.IsNullOrWhiteSpace(model.Landmark))
            {
                locationParts.Add(model.Landmark.Trim());
            }

            var location = string.Join(" - ", locationParts);

            // Require at least one photo.
            if (model.Photos == null || model.Photos.Count == 0)
            {
                ModelState.AddModelError(
                    nameof(model.Photos),
                    "Please upload at least one supporting photo.");
            }

            // Maximum of five photos.
            if (model.Photos != null && model.Photos.Count > 5)
            {
                ModelState.AddModelError(
                    nameof(model.Photos),
                    "You can only upload a maximum of 5 photos.");
            }

            // Validate photo types and sizes.
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

            if (model.Photos != null)
            {
                foreach (var photo in model.Photos)
                {
                    var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();

                    if (!allowedExtensions.Contains(extension))
                    {
                        ModelState.AddModelError(
                            nameof(model.Photos),
                            "Only JPG, JPEG, PNG, and WEBP photos are allowed.");
                        break;
                    }

                    if (photo.Length == 0 || photo.Length > 5 * 1024 * 1024)
                    {
                        ModelState.AddModelError(
                            nameof(model.Photos),
                            "Each photo must be smaller than 5 MB.");
                        break;
                    }
                }
            }

            // If validation fails, reload categories and show the form again.
            if (!ModelState.IsValid)
            {
                LoadCategories(model);
                ViewBag.Email = email;
                return View(model);
            }

            var photoPaths = new List<string>();

            // Save uploaded photos.
            var uploadFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "reports");

            Directory.CreateDirectory(uploadFolder);

            foreach (var photo in model.Photos)
            {
                var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
                var fileName = $"{Guid.NewGuid():N}{extension}";
                var filePath = Path.Combine(uploadFolder, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    photo.CopyTo(stream);
                }

                photoPaths.Add($"/uploads/reports/{fileName}");
            }

            var report = new Report
            {
                ReportNumber = "CC-" +
                    Guid.NewGuid().ToString("N")[..8].ToUpper(),

                FirstName = model.FirstName,
                LastName = model.LastName,
                Email = email,
                CategoryId = model.CategoryId,
                Description = model.Description,
                Location = location,

                PhotoPath = JsonSerializer.Serialize(photoPaths),

                Status = "Submitted",
                DateSubmitted = DateTime.Now
            };

            _context.Reports.Add(report);
            _context.SaveChanges();

            return RedirectToAction(
                nameof(Success),
                new { id = report.ReportNumber });
        }

        // Reload categories whenever the form is displayed.
        private void LoadCategories(ReportSubmissionViewModel model)
        {
            model.Categories = _context.ReportCategories
                .Where(c => c.IsActive)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();
        }

        // ========================================
        // SESSION HELPERS
        // ========================================

        private PendingOtp? GetPendingOtp()
        {
            var json = HttpContext.Session.GetString(OtpSessionKey);
            return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<PendingOtp>(json);
        }

        private void SavePendingOtp(PendingOtp otp)
        {
            HttpContext.Session.SetString(OtpSessionKey, JsonSerializer.Serialize(otp));
        }

        // ========================================
        // EXISTING REPORT FORM
        // ========================================

        [HttpGet]
        public IActionResult Create()
        {
            var model = new ReportSubmissionViewModel();

            model.Categories = _context.ReportCategories
                .Where(c => c.IsActive)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(ReportSubmissionViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.Categories = _context.ReportCategories
                    .Where(c => c.IsActive)
                    .Select(c => new SelectListItem
                    {
                        Value = c.Id.ToString(),
                        Text = c.Name
                    })
                    .ToList();

                return View(model);
            }

            var report = new Report
            {
                ReportNumber = "CC-" + Guid.NewGuid().ToString("N")[..8].ToUpper(),
                StudentNumber = model.StudentNumber,
                Email = model.Email,
                CategoryId = model.CategoryId,
                Description = model.Description,
                Location = model.Location,
                Status = "Submitted",
                DateSubmitted = DateTime.Now
            };

            _context.Reports.Add(report);
            _context.SaveChanges();

            return RedirectToAction("Success", new { id = report.ReportNumber });
        }

        public IActionResult Success(string id)
        {
            ViewBag.ReportNumber = id;
            return View();
        }
    }
}
