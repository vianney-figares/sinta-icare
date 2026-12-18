
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using CampusCare.Data;
using CampusCare.Models;
using CampusCare.Services;
using CampusCare.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CampusCare.Controllers
{
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ILogger<ReportsController> _logger;

        private const string OtpSessionKey = "PendingOtp";
        private const string VerifiedEmailSessionKey = "VerifiedEmail";
        private const int CodeLifetimeMinutes = 10;
        private const int ResendCooldownSeconds = 60;
        private const int MaxAttempts = 5;
        private const int MaxPhotos = 5;
        private const long MaxPhotoSize = 5 * 1024 * 1024;

        private static readonly string[] AllowedExtensions =
        {
            ".jpg", ".jpeg", ".png", ".webp"
        };

        private record PendingOtp(
            string Email,
            string Code,
            DateTime ExpiresUtc,
            DateTime SentUtc,
            int Attempts);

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
        // EMAIL VERIFICATION
        // ========================================

        [HttpGet]
        public async Task<IActionResult> Verify()
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (!string.IsNullOrWhiteSpace(email))
            {
                var hasDraft = await _context.ReportDrafts.AnyAsync(d =>
                    d.Email == email &&
                    !string.IsNullOrWhiteSpace(d.FormDataJson));

                return RedirectToAction(
                    hasDraft ? nameof(DraftChoice) : nameof(Start));
            }

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendCode(string? email)
        {
            email = (email ?? "").Trim();

            if (!new EmailAddressAttribute().IsValid(email))
            {
                return BadRequest(new
                {
                    field = "email",
                    message = "Please enter a valid email address."
                });
            }

            var existing = GetPendingOtp();

            if (existing != null)
            {
                var elapsed =
                    (DateTime.UtcNow - existing.SentUtc).TotalSeconds;

                if (elapsed < ResendCooldownSeconds)
                {
                    var wait = (int)Math.Ceiling(
                        ResendCooldownSeconds - elapsed);

                    return BadRequest(new
                    {
                        field = "email",
                        message = $"Please wait {wait} seconds before requesting a new code.",
                        retryAfter = wait
                    });
                }
            }

            var code = RandomNumberGenerator
                .GetInt32(0, 1_000_000)
                .ToString("D6");

            try
            {
                await _emailService.SendAsync(
                    email,
                    "Your Sinta iCare verification code",
                    $"Your Sinta iCare verification code is: {code}\n\n" +
                    $"This code expires in {CodeLifetimeMinutes} minutes. " +
                    "If you did not request this, you can ignore this email.");
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to send verification code to {Email}",
                    email);

                return StatusCode(500, new
                {
                    field = "email",
                    message = "We couldn't send the code right now. Please try again."
                });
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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmCode(
            string? email,
            string? code)
        {
            email = (email ?? "").Trim();
            code = (code ?? "").Trim();

            var pending = GetPendingOtp();

            if (pending == null ||
                !string.Equals(
                    pending.Email,
                    email,
                    StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new
                {
                    field = "code",
                    message = "Please request a verification code first.",
                    requestNew = true
                });
            }

            if (DateTime.UtcNow > pending.ExpiresUtc)
            {
                HttpContext.Session.Remove(OtpSessionKey);

                return BadRequest(new
                {
                    field = "code",
                    message = "This code has expired. Please request a new one.",
                    requestNew = true
                });
            }

            if (pending.Attempts >= MaxAttempts)
            {
                HttpContext.Session.Remove(OtpSessionKey);

                return BadRequest(new
                {
                    field = "code",
                    message = "Too many incorrect attempts. Please request a new code.",
                    requestNew = true
                });
            }

            if (code != pending.Code)
            {
                SavePendingOtp(
                    pending with { Attempts = pending.Attempts + 1 });

                return BadRequest(new
                {
                    field = "code",
                    message = "Incorrect code. Please try again."
                });
            }

            HttpContext.Session.Remove(OtpSessionKey);

            HttpContext.Session.SetString(
                VerifiedEmailSessionKey,
                pending.Email);

            var hasDraft = await _context.ReportDrafts.AnyAsync(d =>
                d.Email == pending.Email &&
                !string.IsNullOrWhiteSpace(d.FormDataJson));

            return Ok(new
            {
                redirectUrl = Url.Action(
                    hasDraft ? nameof(DraftChoice) : nameof(Start))
            });
        }

        // ========================================
        // DRAFT CHOICE
        // ========================================

        [HttpGet]
        public async Task<IActionResult> DraftChoice()
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Verify));

            var hasDraft = await _context.ReportDrafts.AnyAsync(d =>
                d.Email == email &&
                !string.IsNullOrWhiteSpace(d.FormDataJson));

            if (!hasDraft)
                return RedirectToAction(nameof(Start));

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ContinueDraft()
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Verify));

            return RedirectToAction(nameof(Start));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartNewReport()
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Verify));

            var draft = await _context.ReportDrafts
                .FirstOrDefaultAsync(d => d.Email == email);

            if (draft != null)
            {
                var paths = DeserializePhotoPaths(
                    draft.PhotoPathsJson);

                foreach (var path in paths)
                {
                    var fileName = Path.GetFileName(path);

                    var filePath = Path.Combine(
                        Directory.GetCurrentDirectory(),
                        "wwwroot",
                        "uploads",
                        "report-drafts",
                        fileName);

                    if (System.IO.File.Exists(filePath))
                        System.IO.File.Delete(filePath);
                }

                _context.ReportDrafts.Remove(draft);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Start));
        }

        // ========================================
        // REPORT FORM - GET
        // ========================================

        [HttpGet]
        public async Task<IActionResult> Start()
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Verify));

            var model = new ReportSubmissionViewModel
            {
                Email = email
            };

            var draft = await _context.ReportDrafts
                .FirstOrDefaultAsync(d => d.Email == email);

            var photoPaths = draft == null
                ? new List<string>()
                : DeserializePhotoPaths(draft.PhotoPathsJson);

            ViewBag.DraftPhotoPathsJson =
                JsonSerializer.Serialize(photoPaths);

            ViewBag.DraftRestored = false;
            ViewBag.Email = email;

            if (draft != null &&
                !string.IsNullOrWhiteSpace(draft.FormDataJson))
            {
                try
                {
                    var savedData =
                        JsonSerializer.Deserialize<ReportDraftData>(
                            draft.FormDataJson);

                    if (savedData != null)
                    {
                        ViewBag.DraftRestored = true;

                        model.FirstName = savedData.FirstName ?? "";
                        model.LastName = savedData.LastName ?? "";
                        model.CategoryId = savedData.CategoryId;
                        model.Description = savedData.Description ?? "";
                        model.Area = savedData.Area ?? "";
                        model.Floor = savedData.Floor;
                        model.Wing = savedData.Wing;
                        model.LibraryLocation = savedData.LibraryLocation;
                        model.CampusArea = savedData.CampusArea;
                        model.Landmark = savedData.Landmark;
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogError(ex, "Could not restore report draft.");
                }
            }

            LoadCategories(model);

            return View(model);
        }

        // ========================================
        // REPORT FORM - POST
        // ========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Start(
            ReportSubmissionViewModel model)
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return RedirectToAction(nameof(Verify));

            model.Email = email;
            ModelState.Remove(nameof(model.Email));

            // Build and validate the selected location.
            var locationParts = new List<string>();

            if (string.IsNullOrWhiteSpace(model.Area))
            {
                ModelState.AddModelError(
                    nameof(model.Area),
                    "Please select an area.");
            }
            else
            {
                locationParts.Add(model.Area);

                switch (model.Area)
                {
                    case "Main Academic Building":

                        if (string.IsNullOrWhiteSpace(model.Floor))
                            ModelState.AddModelError(
                                nameof(model.Floor),
                                "Please select a floor.");

                        if (string.IsNullOrWhiteSpace(model.Wing))
                            ModelState.AddModelError(
                                nameof(model.Wing),
                                "Please select a wing.");

                        if (!string.IsNullOrWhiteSpace(model.Floor))
                            locationParts.Add(model.Floor);

                        if (!string.IsNullOrWhiteSpace(model.Wing))
                            locationParts.Add(model.Wing);

                        break;

                    case "Ninoy Aquino Library":

                        if (string.IsNullOrWhiteSpace(model.LibraryLocation))
                            ModelState.AddModelError(
                                nameof(model.LibraryLocation),
                                "Please select a library location.");

                        if (!string.IsNullOrWhiteSpace(model.LibraryLocation))
                            locationParts.Add(model.LibraryLocation);

                        break;

                    case "Campus Grounds and Outdoor Areas":

                        if (string.IsNullOrWhiteSpace(model.CampusArea))
                            ModelState.AddModelError(
                                nameof(model.CampusArea),
                                "Please select a campus area.");

                        if (!string.IsNullOrWhiteSpace(model.CampusArea))
                            locationParts.Add(model.CampusArea);

                        break;

                    case "Charlie del Rosario Building":
                    case "Tahanan ng Alumni":
                        break;

                    default:
                        ModelState.AddModelError(
                            nameof(model.Area),
                            "Please select a valid area.");
                        break;
                }
            }

            if (!string.IsNullOrWhiteSpace(model.Landmark))
                locationParts.Add(model.Landmark.Trim());

            var location = string.Join(" - ", locationParts);

            // Retrieve the saved draft and previously uploaded photos.
            var draft = await _context.ReportDrafts
                .FirstOrDefaultAsync(d => d.Email == email);

            var existingPhotoPaths = draft == null
                ? new List<string>()
                : DeserializePhotoPaths(draft.PhotoPathsJson);

            var newPhotos = model.Photos?
                .Where(p => p != null)
                .ToList() ?? new List<IFormFile>();

            var totalPhotos = existingPhotoPaths.Count + newPhotos.Count;

            if (totalPhotos == 0)
            {
                ModelState.AddModelError(
                    nameof(model.Photos),
                    "Please upload at least one supporting photo.");
            }

            if (totalPhotos > MaxPhotos)
            {
                ModelState.AddModelError(
                    nameof(model.Photos),
                    "You can only upload a maximum of 5 photos.");
            }

            foreach (var photo in newPhotos)
            {
                var extension = Path.GetExtension(photo.FileName)
                    .ToLowerInvariant();

                if (!AllowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError(
                        nameof(model.Photos),
                        "Only JPG, JPEG, PNG, and WEBP photos are allowed.");

                    break;
                }

                if (photo.Length == 0 || photo.Length > MaxPhotoSize)
                {
                    ModelState.AddModelError(
                        nameof(model.Photos),
                        "Each photo must be smaller than 5 MB.");

                    break;
                }
            }

            // Check that every previously uploaded photo still exists.
            var draftFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "report-drafts");

            foreach (var oldPath in existingPhotoPaths)
            {
                var fileName = Path.GetFileName(oldPath);

                var oldFile = Path.Combine(draftFolder, fileName);

                if (!System.IO.File.Exists(oldFile))
                {
                    ModelState.AddModelError(
                        nameof(model.Photos),
                        "An uploaded photo could not be found. Please upload it again.");

                    break;
                }
            }

            if (!ModelState.IsValid)
            {
                LoadCategories(model);

                ViewBag.Email = email;
                ViewBag.DraftPhotoPathsJson =
                    JsonSerializer.Serialize(existingPhotoPaths);

                return View(model);
            }

            // Prepare permanent report photo storage.
            var permanentFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "reports");

            Directory.CreateDirectory(permanentFolder);

            var photoPaths = new List<string>();

            // Move previously uploaded draft photos.
            foreach (var oldPath in existingPhotoPaths)
            {
                var fileName = Path.GetFileName(oldPath);

                var oldFile = Path.Combine(draftFolder, fileName);
                var newFile = Path.Combine(permanentFolder, fileName);

                System.IO.File.Move(oldFile, newFile);

                photoPaths.Add("/uploads/reports/" + fileName);
            }

            // Save newly selected photos exactly once.
            foreach (var photo in newPhotos)
            {
                var extension = Path.GetExtension(photo.FileName)
                    .ToLowerInvariant();

                var fileName = $"{Guid.NewGuid():N}{extension}";

                var filePath = Path.Combine(
                    permanentFolder,
                    fileName);

                using (var stream = new FileStream(
                    filePath,
                    FileMode.CreateNew))
                {
                    await photo.CopyToAsync(stream);
                }

                photoPaths.Add("/uploads/reports/" + fileName);
            }

            var report = new Report
            {
                ReportNumber = GenerateReportNumber(),
                FirstName = model.FirstName,
                LastName = model.LastName,
                Email = email,
                CategoryId = model.CategoryId,
                Description = model.Description,
                Location = location,
                PhotoPath = JsonSerializer.Serialize(photoPaths),
                Severity = null,
                Priority = null,
                Status = "Not Assessed",
                DateSubmitted = DateTime.Now
            };

            _context.Reports.Add(report);

            // Remove the saved draft after successful report creation.
            if (draft != null)
                _context.ReportDrafts.Remove(draft);

            await _context.SaveChangesAsync();

            try
            {
                await _emailService.SendAsync(
                    report.Email,
                    "Your Sinta iCare Report Has Been Submitted",
                    $"""
                    Dear {report.FirstName},

                    Your campus concern has been successfully submitted to Sinta iCare.

                    Your report number is: {report.ReportNumber}

                    Please keep this number safe. You will need it to track your report.

                    Current status: Submitted

                    Thank you for helping us improve our campus.

                    Sinta iCare Team
                    """);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Report {ReportNumber} was saved, but the confirmation email could not be sent.",
                    report.ReportNumber);
            }

            return RedirectToAction(
                nameof(Success),
                new { id = report.ReportNumber });
        }

        // ========================================
        // SAVE DRAFT
        // ========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveDraft(
            [FromBody] ReportDraftData data)
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return Unauthorized();

            if (data == null)
                return BadRequest(new { message = "Draft data is missing." });

            var draft = await _context.ReportDrafts
                .FirstOrDefaultAsync(d => d.Email == email);

            var now = DateTime.UtcNow;

            if (draft == null)
            {
                draft = new ReportDraft
                {
                    Email = email,
                    CreatedAt = now,
                    UpdatedAt = now,
                    PhotoPathsJson = "[]"
                };

                _context.ReportDrafts.Add(draft);
            }

            draft.FormDataJson = JsonSerializer.Serialize(data);
            draft.UpdatedAt = now;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Draft saved.",
                updatedAt = draft.UpdatedAt
            });
        }

        [HttpGet]
        public async Task<IActionResult> GetDraft()
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return Unauthorized();

            var draft = await _context.ReportDrafts
                .AsNoTracking()
                .FirstOrDefaultAsync(d => d.Email == email);

            if (draft == null ||
                string.IsNullOrWhiteSpace(draft.FormDataJson))
                return NotFound();

            ReportDraftData? data;

            try
            {
                data = JsonSerializer.Deserialize<ReportDraftData>(
                    draft.FormDataJson);
            }
            catch (JsonException)
            {
                return BadRequest(new
                {
                    message = "The saved draft could not be read."
                });
            }

            return Ok(new
            {
                form = data,
                photoPaths = DeserializePhotoPaths(draft.PhotoPathsJson),
                updatedAt = draft.UpdatedAt
            });
        }

        // ========================================
        // DRAFT PHOTO UPLOAD
        // ========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadDraftPhoto(
            IFormFile photo)
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return Unauthorized();

            if (photo == null || photo.Length == 0)
            {
                return BadRequest(new
                {
                    message = "Please select a photo."
                });
            }

            if (photo.Length > MaxPhotoSize)
            {
                return BadRequest(new
                {
                    message = "Each photo must be smaller than 5 MB."
                });
            }

            var extension = Path.GetExtension(photo.FileName)
                .ToLowerInvariant();

            if (!AllowedExtensions.Contains(extension))
            {
                return BadRequest(new
                {
                    message = "Only JPG, JPEG, PNG, and WEBP photos are allowed."
                });
            }

            var draft = await _context.ReportDrafts
                .FirstOrDefaultAsync(d => d.Email == email);

            if (draft == null)
            {
                draft = new ReportDraft
                {
                    Email = email,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    PhotoPathsJson = "[]"
                };

                _context.ReportDrafts.Add(draft);
            }

            var photoPaths = DeserializePhotoPaths(
                draft.PhotoPathsJson);

            if (photoPaths.Count >= MaxPhotos)
            {
                return BadRequest(new
                {
                    message = "You can only upload a maximum of 5 photos."
                });
            }

            var uploadFolder = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "report-drafts");

            Directory.CreateDirectory(uploadFolder);

            var fileName = $"{Guid.NewGuid():N}{extension}";
            var filePath = Path.Combine(uploadFolder, fileName);

            using (var stream = new FileStream(
                filePath,
                FileMode.CreateNew))
            {
                await photo.CopyToAsync(stream);
            }

            var savedPath = "/uploads/report-drafts/" + fileName;

            photoPaths.Add(savedPath);

            draft.PhotoPathsJson =
                JsonSerializer.Serialize(photoPaths);

            draft.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                photoPath = savedPath,
                photoPaths
            });
        }

        // ========================================
        // REMOVE DRAFT PHOTO
        // ========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveDraftPhoto(
            [FromBody] string photoPath)
        {
            var email = HttpContext.Session.GetString(
                VerifiedEmailSessionKey);

            if (string.IsNullOrWhiteSpace(email))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(photoPath))
                return BadRequest();

            var draft = await _context.ReportDrafts
                .FirstOrDefaultAsync(d => d.Email == email);

            if (draft == null)
                return NotFound();

            var photoPaths = DeserializePhotoPaths(
                draft.PhotoPathsJson);

            if (!photoPaths.Contains(photoPath))
                return NotFound();

            photoPaths.Remove(photoPath);

            var fileName = Path.GetFileName(photoPath);

            var filePath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "wwwroot",
                "uploads",
                "report-drafts",
                fileName);

            if (System.IO.File.Exists(filePath))
                System.IO.File.Delete(filePath);

            draft.PhotoPathsJson =
                JsonSerializer.Serialize(photoPaths);

            draft.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new { photoPaths });
        }

        // ========================================
        // EXISTING CREATE ACTIONS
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
        public async Task<IActionResult> Create(
            ReportSubmissionViewModel model)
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
                ReportNumber = GenerateReportNumber(),
                StudentNumber = model.StudentNumber,
                Email = model.Email,
                CategoryId = model.CategoryId,
                Description = model.Description,
                Location = model.Location,
                Severity = null,
                Priority = null,
                Status = "Not Assessed",
                DateSubmitted = DateTime.Now
            };

            _context.Reports.Add(report);
            await _context.SaveChangesAsync();

            try
            {
                await _emailService.SendAsync(
                    report.Email,
                    "Your Sinta iCare Report Has Been Submitted",
                    $"""
                    Your campus concern has been successfully submitted to Sinta iCare.

                    Your report number is: {report.ReportNumber}

                    Please keep this number safe. You will need it to track your report.

                    Current status: Submitted

                    Thank you for helping us improve our campus.

                    Sinta iCare Team
                    """);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Could not send confirmation email for {ReportNumber}.",
                    report.ReportNumber);
            }

            return RedirectToAction(
                nameof(Success),
                new { id = report.ReportNumber });
        }

        [HttpGet]
        public IActionResult Success(string id)
        {
            ViewBag.ReportNumber = id;
            return View();
        }

        // ========================================
        // HELPERS
        // ========================================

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

        private static List<string> DeserializePhotoPaths(
            string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return new List<string>();

            try
            {
                return JsonSerializer.Deserialize<List<string>>(json)
                    ?? new List<string>();
            }
            catch (JsonException)
            {
                return new List<string>();
            }
        }

        private PendingOtp? GetPendingOtp()
        {
            var json = HttpContext.Session.GetString(OtpSessionKey);

            return string.IsNullOrEmpty(json)
                ? null
                : JsonSerializer.Deserialize<PendingOtp>(json);
        }

        private void SavePendingOtp(PendingOtp otp)
        {
            HttpContext.Session.SetString(
                OtpSessionKey,
                JsonSerializer.Serialize(otp));
        }

        private string GenerateReportNumber()
        {
            const string digits = "0123456789";
            const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

            string reportNumber;

            do
            {
                var number = new string(
                    Enumerable.Range(0, 3)
                        .Select(_ =>
                            digits[RandomNumberGenerator.GetInt32(
                                digits.Length)])
                        .ToArray());

                var code = new string(
                    Enumerable.Range(0, 3)
                        .Select(_ =>
                            letters[RandomNumberGenerator.GetInt32(
                                letters.Length)])
                        .ToArray());

                reportNumber = number + code;

            } while (_context.Reports.Any(
                r => r.ReportNumber == reportNumber));

            return reportNumber;
        }
    }
}
