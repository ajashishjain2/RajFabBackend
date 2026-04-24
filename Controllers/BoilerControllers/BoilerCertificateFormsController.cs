using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RajFabAPI.Constants;
using RajFabAPI.Data;
using RajFabAPI.Models;
using RajFabAPI.Models.BoilerModels;
using RajFabAPI.Services.Interface;
using System.Text.Json;


namespace RajFabAPI.Controllers.BoilerControllers
{
    [ApiController]
    [Tags("Boiler Certificate Forms")]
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

            var applicationHistory = await _db.ApplicationHistories
                .AsNoTracking()
                .Where(x => x.ApplicationId == applicationId)
                .OrderByDescending(x => x.ActionDate)
                .ToListAsync();

            var transactionHistory = await _db.Set<Transaction>()
                .AsNoTracking()
                .Where(t => t.ApplicationId == applicationId)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            return Ok(new
            {
                success = true,
                applicationId = entity.ApplicationId,
                status = entity.Status,
                data,
                createdAt = entity.CreatedAt,
                applicationHistory,
                transactionHistory
            });
        }

        private async Task<IActionResult> GetAllByType(string certType)
        {
            var userId = GetUserId();
            var query = _db.BoilerCertificateApplications
                .Where(x => x.CertificateType == certType)
                .OrderByDescending(x => x.CreatedAt)
                .AsQueryable();

            // Filter by user if authenticated as applicant
            if (userId != Guid.Empty && !User.IsInRole("Admin") && !User.IsInRole("Inspector"))
            {
                query = query.Where(x => x.UserId == userId);
            }

            var list = await query.Select(x => new
            {
                x.Id,
                x.ApplicationId,
                x.CertificateType,
                x.UserId,
                x.Status,
                x.CreatedAt,
                x.UpdatedAt
            }).ToListAsync();

            return Ok(new { success = true, count = list.Count, data = list });
        }

        // ── BOE Certificate ──────────────────────────────────────────────────
        [HttpPost("api/BOECertificate/create")]
        public Task<IActionResult> CreateBOE([FromBody] JsonElement body) => CreateCertificate(AppConstants.ApplicationTypeNames.BoilerBoeAttendant, "BOE", body);

        [HttpGet("api/BOECertificate/application/{applicationId}")]
        public Task<IActionResult> GetBOE(string applicationId) => GetByAppId(AppConstants.ApplicationTypeNames.BoilerBoeAttendant, applicationId);

        [HttpGet("api/BOECertificate/all")]
        public Task<IActionResult> GetAllBOE() => GetAllByType(AppConstants.ApplicationTypeNames.BoilerBoeAttendant);

        // ── FOE Certificate ──────────────────────────────────────────────────
        [HttpPost("api/FOECertificate/create")]
        public Task<IActionResult> CreateFOE([FromBody] JsonElement body) => CreateCertificate(AppConstants.ApplicationTypeNames.BoilerFoeAttendant, "FOE", body);

        [HttpGet("api/FOECertificate/application/{applicationId}")]
        public Task<IActionResult> GetFOE(string applicationId) => GetByAppId(AppConstants.ApplicationTypeNames.BoilerFoeAttendant, applicationId);

        [HttpGet("api/FOECertificate/all")]
        public Task<IActionResult> GetAllFOE() => GetAllByType(AppConstants.ApplicationTypeNames.BoilerFoeAttendant);

        // ── BO Attendant Certificate ─────────────────────────────────────────
        [HttpPost("api/BOAttendantCertificate/create")]
        public Task<IActionResult> CreateBOAttendant([FromBody] JsonElement body) => CreateCertificate(AppConstants.ApplicationTypeNames.BoilerAttendant, "BOAT", body);

        [HttpGet("api/BOAttendantCertificate/application/{applicationId}")]
        public Task<IActionResult> GetBOAttendant(string applicationId) => GetByAppId(AppConstants.ApplicationTypeNames.BoilerAttendant, applicationId);

        [HttpGet("api/BOAttendantCertificate/all")]
        public Task<IActionResult> GetAllBOAttendant() => GetAllByType(AppConstants.ApplicationTypeNames.BoilerAttendant);

        // ── FO Attendant Certificate ─────────────────────────────────────────
        [HttpPost("api/FOAttendantCertificate/create")]
        public Task<IActionResult> CreateFOAttendant([FromBody] JsonElement body) => CreateCertificate(AppConstants.ApplicationTypeNames.BoilerFoAttendant, "FOAT", body);

        [HttpGet("api/FOAttendantCertificate/application/{applicationId}")]
        public Task<IActionResult> GetFOAttendant(string applicationId) => GetByAppId(AppConstants.ApplicationTypeNames.BoilerFoAttendant, applicationId);

        [HttpGet("api/FOAttendantCertificate/all")]
        public Task<IActionResult> GetAllFOAttendant() => GetAllByType(AppConstants.ApplicationTypeNames.BoilerFoAttendant);

        // ── Boiler Component / Fitting ───────────────────────────────────────
        [HttpPost("api/BoilerComponentFitting/create")]
        //public Task<IActionResult> CreateComponentFitting([FromBody] JsonElement body) => CreateCertificate("BoilerComponentFitting", "BCF", body);
        public Task<IActionResult> CreateComponentFitting([FromBody] JsonElement body) => CreateCertificate(AppConstants.ApplicationTypeNames.BoilerComponentFitting, "BCF", body);

        [HttpGet("api/BoilerComponentFitting/application/{applicationId}")]
        public Task<IActionResult> GetComponentFitting(string applicationId) => GetByAppId(AppConstants.ApplicationTypeNames.BoilerComponentFitting, applicationId);

        [HttpGet("api/BoilerComponentFitting/all")]
        public Task<IActionResult> GetAllComponentFitting() => GetAllByType(AppConstants.ApplicationTypeNames.BoilerComponentFitting);

        // ── Boiler Manufacture Drawing ───────────────────────────────────────
        [HttpPost("api/BoilerManufactureDrawing/create")]
        public Task<IActionResult> CreateManufactureDrawing([FromBody] JsonElement body) => CreateCertificate(AppConstants.ApplicationTypeNames.BoilerDrawingRegistration, "BMD", body);

        [HttpGet("api/BoilerManufactureDrawing/application/{applicationId}")]
        public Task<IActionResult> GetManufactureDrawing(string applicationId) => GetByAppId(AppConstants.ApplicationTypeNames.BoilerDrawingRegistration, applicationId);

        [HttpGet("api/BoilerManufactureDrawing/all")]
        public Task<IActionResult> GetAllManufactureDrawing() => GetAllByType(AppConstants.ApplicationTypeNames.BoilerDrawingRegistration);

        // ── Hazardous Worker Registration ────────────────────────────────────
        [HttpPost("api/HazardousWorker/create")]
        public Task<IActionResult> CreateHazardousWorker([FromBody] JsonElement body) => CreateCertificate(AppConstants.ApplicationTypeNames.BoilerHazardousWorkerRegistration, "HZW", body);

        [HttpGet("api/HazardousWorker/application/{applicationId}")]
        public Task<IActionResult> GetHazardousWorker(string applicationId) => GetByAppId(AppConstants.ApplicationTypeNames.BoilerHazardousWorkerRegistration, applicationId);

        [HttpGet("api/HazardousWorker/all")]
        public Task<IActionResult> GetAllHazardousWorker() => GetAllByType(AppConstants.ApplicationTypeNames.BoilerHazardousWorkerRegistration);
    }
}
