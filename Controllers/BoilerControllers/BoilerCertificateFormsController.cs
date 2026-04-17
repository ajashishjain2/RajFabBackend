using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.Models;
using RajFabAPI.Models.BoilerModels;
using RajFabAPI.Services.Interface;
using System.Text.Json;

namespace RajFabAPI.Controllers.BoilerControllers
{
    [ApiController]
    public class BoilerCertificateFormsController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IPaymentService _paymentService;

        public BoilerCertificateFormsController(ApplicationDbContext db, IPaymentService paymentService)
        {
            _db = db;
            _paymentService = paymentService;
        }

        private Guid GetUserId()
        {
            var userId = User.FindFirst("userId")?.Value;
            return Guid.TryParse(userId, out var parsed) ? parsed : Guid.Empty;
        }

        private string GenerateApplicationId(string prefix)
        {
            return $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString()[..8].ToUpper()}";
        }

        private async Task<IActionResult> CreateCertificate(string certType, string prefix, JsonElement body)
        {
            var userId = GetUserId();
            if (userId == Guid.Empty)
                return Unauthorized(new { success = false, message = "Invalid user." });

            var applicationId = GenerateApplicationId(prefix);

            var entity = new BoilerCertificateApplication
            {
                ApplicationId = applicationId,
                CertificateType = certType,
                UserId = userId,
                DataJson = body.GetRawText(),
                Status = "Submitted"
            };

            _db.BoilerCertificateApplications.Add(entity);

            // Add ApplicationRegistration for tracking
            var module = await _db.Set<FormModule>()
                .FirstOrDefaultAsync(m => m.Name == certType)
                ?? await _db.Set<FormModule>()
                .FirstOrDefaultAsync(m => m.Name.Contains(certType));

            var moduleId = module?.Id ?? Guid.Empty;

            if (module != null)
            {
                var appReg = new ApplicationRegistration
                {
                    Id = Guid.NewGuid().ToString(),
                    ModuleId = module.Id,
                    UserId = userId,
                    ApplicationId = applicationId,
                    ApplicationRegistrationNumber = applicationId,
                    CreatedDate = DateTime.Now,
                    UpdatedDate = DateTime.Now
                };
                _db.ApplicationRegistrations.Add(appReg);
            }

            _db.ApplicationHistories.Add(new ApplicationHistory
            {
                ApplicationId = applicationId,
                ApplicationType = certType,
                Action = "Application Submitted",
                PreviousStatus = null,
                NewStatus = "Pending",
                Comments = "Application Submitted and sent for payment",
                ActionBy = userId.ToString(),
                ActionByName = "Applicant",
                ActionDate = DateTime.Now
            });

            await _db.SaveChangesAsync();

            // Trigger payment
            var user = await _db.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user != null)
            {
                try
                {
                    var html = await _paymentService.ActionRequestPaymentRPP(
                        500m,
                        user.FullName,
                        user.Mobile,
                        user.Email,
                        user.Username,
                        "4157FE34BBAE3A958D8F58CCBFAD7",
                        "UWf6a7cDCP",
                        applicationId,
                        moduleId.ToString(),
                        userId.ToString()
                    );

                    if (!string.IsNullOrEmpty(html) && html.Contains("<html", StringComparison.OrdinalIgnoreCase))
                    {
                        return Ok(new { success = true, html });
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Payment initiation failed for {certType}/{applicationId}: {ex.Message}");
                    Console.WriteLine($"Payment exception details: {ex}");
                }
            }

            return Ok(new { success = true, message = $"{certType} application submitted successfully.", applicationId });
        }

        private async Task<IActionResult> GetByAppId(string certType, string applicationId)
        {
            var entity = await _db.BoilerCertificateApplications
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId && x.CertificateType == certType);

            if (entity == null)
                return NotFound(new { success = false, message = "Application not found." });

            var data = JsonSerializer.Deserialize<object>(entity.DataJson);
            return Ok(new { success = true, applicationId = entity.ApplicationId, status = entity.Status, data, createdAt = entity.CreatedAt });
        }

        // ── BOE Certificate ──────────────────────────────────────────────────
        [HttpPost("api/BOECertificate/create")]
        public Task<IActionResult> CreateBOE([FromBody] JsonElement body) => CreateCertificate("BOE", "BOE", body);

        [HttpGet("api/BOECertificate/application/{applicationId}")]
        public Task<IActionResult> GetBOE(string applicationId) => GetByAppId("BOE", applicationId);

        // ── FOE Certificate ──────────────────────────────────────────────────
        [HttpPost("api/FOECertificate/create")]
        public Task<IActionResult> CreateFOE([FromBody] JsonElement body) => CreateCertificate("FOE", "FOE", body);

        [HttpGet("api/FOECertificate/application/{applicationId}")]
        public Task<IActionResult> GetFOE(string applicationId) => GetByAppId("FOE", applicationId);

        // ── BO Attendant Certificate ─────────────────────────────────────────
        [HttpPost("api/BOAttendantCertificate/create")]
        public Task<IActionResult> CreateBOAttendant([FromBody] JsonElement body) => CreateCertificate("BOAttendant", "BOAT", body);

        [HttpGet("api/BOAttendantCertificate/application/{applicationId}")]
        public Task<IActionResult> GetBOAttendant(string applicationId) => GetByAppId("BOAttendant", applicationId);

        // ── FO Attendant Certificate ─────────────────────────────────────────
        [HttpPost("api/FOAttendantCertificate/create")]
        public Task<IActionResult> CreateFOAttendant([FromBody] JsonElement body) => CreateCertificate("FOAttendant", "FOAT", body);

        [HttpGet("api/FOAttendantCertificate/application/{applicationId}")]
        public Task<IActionResult> GetFOAttendant(string applicationId) => GetByAppId("FOAttendant", applicationId);

        // ── Boiler Component / Fitting ───────────────────────────────────────
        [HttpPost("api/BoilerComponentFitting/create")]
        public Task<IActionResult> CreateComponentFitting([FromBody] JsonElement body) => CreateCertificate("BoilerComponentFitting", "BCF", body);

        [HttpGet("api/BoilerComponentFitting/application/{applicationId}")]
        public Task<IActionResult> GetComponentFitting(string applicationId) => GetByAppId("BoilerComponentFitting", applicationId);

        // ── Boiler Manufacture Drawing ───────────────────────────────────────
        [HttpPost("api/BoilerManufactureDrawing/create")]
        public Task<IActionResult> CreateManufactureDrawing([FromBody] JsonElement body) => CreateCertificate("BoilerManufactureDrawing", "BMD", body);

        [HttpGet("api/BoilerManufactureDrawing/application/{applicationId}")]
        public Task<IActionResult> GetManufactureDrawing(string applicationId) => GetByAppId("BoilerManufactureDrawing", applicationId);

        // ── Hazardous Worker Registration ────────────────────────────────────
        [HttpPost("api/HazardousWorker/create")]
        public Task<IActionResult> CreateHazardousWorker([FromBody] JsonElement body) => CreateCertificate("HazardousWorker", "HZW", body);

        [HttpGet("api/HazardousWorker/application/{applicationId}")]
        public Task<IActionResult> GetHazardousWorker(string applicationId) => GetByAppId("HazardousWorker", applicationId);
    }
}
