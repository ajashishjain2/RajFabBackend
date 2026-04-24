using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RajFabAPI.DTOs;
using RajFabAPI.Services;
using RajFabAPI.Services.Interface;
using System.Net;
using static RajFabAPI.Constants.AppConstants;

namespace RajFabAPI.Controllers.BoilerControllers
{
    [ApiController]
    [Route("api/boilers")]
    public class BoilerRegisterController : ControllerBase
    {
        private readonly IBoilerRegistartionService _boilerService;
        private readonly IESignService _eSignService;
        private readonly ILogger<BoilerRegisterController> _logger;

        public BoilerRegisterController(IBoilerRegistartionService boilerService, IESignService eSignService, ILogger<BoilerRegisterController> logger)
        {
            _boilerService = boilerService;
            _eSignService = eSignService;
            _logger = logger;
        }

        private Guid GetUserIdOrEmpty()
        {
            var userId = User.FindFirst("userId")?.Value ?? User.FindFirst("UserId")?.Value;
            return Guid.TryParse(userId, out var parsed) ? parsed : Guid.Empty;
        }

        [Authorize]
        [HttpPost("generateCertificate/{applicationId}")]
        public async Task<IActionResult> GenerateRegistrationCertificate([FromBody] CertificateRequestDto dto, string applicationId)
        {
            var userId = GetUserIdOrEmpty();
            if (userId == Guid.Empty) return Unauthorized("Invalid user.");
            try
            {
                var decoded = WebUtility.UrlDecode(applicationId);
                var certificateId = await _boilerService.GenerateRegistrationCertificateAsync(dto ?? new CertificateRequestDto(), userId, decoded);
                var html = await _eSignService.GenerateCertificateESignHtmlAsync(certificateId);
                return Ok(new { html });
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (KeyNotFoundException ex) { return NotFound(ex.Message); }
            catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating boiler registration certificate for {ApplicationId}", applicationId);
                return StatusCode(StatusCodes.Status500InternalServerError, "An error occurred while generating the certificate.");
            }
        }

        [Authorize]
        [HttpPost("repairmodification/generateCertificate/{applicationId}")]
        public async Task<IActionResult> GenerateRepairModificationCertificate([FromBody] CertificateRequestDto dto, string applicationId)
        {
            var userId = GetUserIdOrEmpty();
            if (userId == Guid.Empty) return Unauthorized("Invalid user.");
            try
            {
                var decoded = WebUtility.UrlDecode(applicationId);
                var certificateId = await _boilerService.GenerateRepairModificationCertificateAsync(dto ?? new CertificateRequestDto(), userId, decoded);
                var html = await _eSignService.GenerateCertificateESignHtmlAsync(certificateId);
                return Ok(new { html });
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (KeyNotFoundException ex) { return NotFound(ex.Message); }
            catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating boiler repair/modification certificate for {ApplicationId}", applicationId);
                return StatusCode(StatusCodes.Status500InternalServerError, "An error occurred while generating the certificate.");
            }
        }

        [Authorize]
        [HttpPost("closure/generateCertificate/{applicationId}")]
        public async Task<IActionResult> GenerateClosureCertificate([FromBody] CertificateRequestDto dto, string applicationId)
        {
            var userId = GetUserIdOrEmpty();
            if (userId == Guid.Empty) return Unauthorized("Invalid user.");
            try
            {
                var decoded = WebUtility.UrlDecode(applicationId);
                var certificateId = await _boilerService.GenerateClosureCertificateAsync(dto ?? new CertificateRequestDto(), userId, decoded);
                var html = await _eSignService.GenerateCertificateESignHtmlAsync(certificateId);
                return Ok(new { html });
            }
            catch (ArgumentException ex) { return BadRequest(ex.Message); }
            catch (KeyNotFoundException ex) { return NotFound(ex.Message); }
            catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating boiler closure certificate for {ApplicationId}", applicationId);
                return StatusCode(StatusCodes.Status500InternalServerError, "An error occurred while generating the certificate.");
            }
        }

        [HttpPost("create")]
        public async Task<IActionResult> Create([FromBody] CreateBoilerRegistrationDto dto)
        {
            var userId = User.FindFirst("userId")?.Value;
            var userIdGuid = Guid.TryParse(userId, out var parsedGuid) ? parsedGuid : Guid.Empty;

            if (userIdGuid == Guid.Empty)
                return Unauthorized("Invalid user.");
            var type = "new";
            if (!string.IsNullOrWhiteSpace(dto.TransferType))
                type = "transfer";
            // Saves application to DB and returns payment gateway HTML
            var html = await _boilerService.SaveBoilerAsync(dto, userIdGuid, type, null);

            return CreatedAtAction(null, new { html }, new { html });
        }

        [HttpPost("renew")]
        public async Task<IActionResult> Renew([FromBody] RenewalBoilerDto dto)
        {
            var userId = User.FindFirst("userId")?.Value;
            var userIdGuid = Guid.TryParse(userId, out var parsedGuid) ? parsedGuid : Guid.Empty;

            if (userIdGuid == Guid.Empty)
                return Unauthorized("Invalid user.");

            var appId = await _boilerService.RenewBoilerAsync(dto, userIdGuid);

            return Ok(new
            {
                message = "Boiler renewed successfully",
                applicationId = appId
            });
        }

        [HttpPost("amend")]
        public async Task<IActionResult> AmendBoiler([FromQuery] string boilerRegistrationNo, [FromBody] CreateBoilerRegistrationDto dto)
        {
            try
            {
                var userId = User.FindFirst("userId")?.Value;
                var userIdGuid = Guid.TryParse(userId, out var parsedGuid)
                    ? parsedGuid
                    : Guid.Empty;

                if (userIdGuid == Guid.Empty)
                    return Unauthorized("Invalid user.");

                if (string.IsNullOrWhiteSpace(boilerRegistrationNo))
                    return BadRequest("BoilerRegistrationNo is required for amendment.");

                var applicationId = await _boilerService.SaveBoilerAsync(
                    dto,
                    userIdGuid,
                    "amend",                 // ?? important
                    boilerRegistrationNo     // ?? existing boiler number
                );

                return Ok(new
                {
                    message = "Boiler Amendment Application Submitted Successfully",
                    applicationId = applicationId
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    message = ex.Message
                });
            }
        }

        [HttpGet("getbyid/{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _boilerService.GetByIdAsync(id);

            if (result == null)
                return NotFound("Boiler not found.");

            return Ok(result);
        }

        [HttpGet("{applicationId}")]
        public async Task<IActionResult> GetByApplicationId(string applicationId)
        {
            var result = await _boilerService.GetByApplicationIdAsync(WebUtility.UrlDecode(applicationId));

            if (result == null)
                return NotFound("Boiler not found.");

            return Ok(result);
        }

        [HttpGet("all")]
        public async Task<IActionResult> GetAllWithDetails()
        {
            var result = await _boilerService.GetAllFullAsync();
            return Ok(result);
        }

        [HttpGet("reg/{registrationNo}")]
        public async Task<IActionResult> GetLatestApproved(string registrationNo)
        {
            if (string.IsNullOrWhiteSpace(WebUtility.UrlDecode(registrationNo)))
                return BadRequest("BoilerRegistrationNo is required.");

            var result = await _boilerService.GetLatestApprovedByRegistrationNoAsync(registrationNo);

            if (result == null)
                return NotFound("No approved record found.");

            return Ok(result);
        }

        [HttpPost("update")]
        public async Task<IActionResult> UpdateByApplicationId(string applicationId, [FromBody] CreateBoilerRegistrationDto dto)
        {
            var userId = User.FindFirst("userId")?.Value;
            var userIdGuid = Guid.TryParse(userId, out var parsedGuid)
                ? parsedGuid
                : Guid.Empty;

            if (userIdGuid == Guid.Empty)
                return Unauthorized("Invalid user.");

            var result = await _boilerService
                .UpdateBoilerAsync(WebUtility.UrlDecode(applicationId), dto);

            if (!result)
                return NotFound("Boiler not found.");

            return Ok(new
            {
                message = "Boiler updated successfully"
            });
        }

        [HttpPost("closure")]
        public async Task<IActionResult> CloseBoiler([FromBody] CreateBoilerClosureDto dto)
        {
            var userId = Guid.Parse(User.FindFirst("UserId")!.Value);

            var result = await _boilerService.CreateClosureAsync(dto, userId);

            if (result != null && result.Contains("<html", StringComparison.OrdinalIgnoreCase))
                return Ok(new { success = true, html = result });

            return Ok(new
            {
                success = true,
                Message = "Boiler closure application submitted.",
                ApplicationId = result
            });
        }

        [HttpPost("closure/update")]
        public async Task<IActionResult> UpdateClosure(string applicationId, [FromBody] UpdateBoilerClosureDto dto)
        {
            var userId = Guid.Parse(User.FindFirst("UserId")!.Value);

            await _boilerService.UpdateClosureAsync(WebUtility.UrlDecode(applicationId), dto, userId);

            return Ok(new { message = "Closure updated successfully." });
        }

        [HttpGet("closure/getbyid")]
        public async Task<IActionResult> GetClosureByApplicationId([FromQuery] string applicationId)
        {
            var result = await _boilerService.GetClosureByApplicationIdAsync(WebUtility.UrlDecode(applicationId));

            if (result == null)
                return NotFound("Closure application not found.");

            return Ok(result);
        }

        [HttpGet("closures/getall")]
        public async Task<IActionResult> GetAllClosures()
        {
            var result = await _boilerService.GetAllClosuresAsync();
            return Ok(result);
        }

        [HttpPost("repairmodification")]
        public async Task<IActionResult> CreateRepair([FromBody] CreateBoilerRepairDto dto)
        {
            var userId = Guid.Parse(User.FindFirst("UserId")!.Value);

            var result = await _boilerService.CreateRepairAsync(dto, userId);

            if (result != null && result.Contains("<html", StringComparison.OrdinalIgnoreCase))
                return Ok(new { success = true, html = result });

            return Ok(new { success = true, ApplicationId = result });
        }

        [HttpPost("generate-pdf/{applicationId}")]
        public async Task<IActionResult> GeneratePdf(string applicationId)
        {
            var filePath = await _boilerService.GenerateBoilerApplicationPdfAsync(System.Net.WebUtility.UrlDecode(applicationId));
            return Ok(new { success = true, message = "PDF generated successfully" });
        }

        [HttpGet("repairmodification/all")]
        public async Task<IActionResult> GetAllRepairs()
        {
            var result = await _boilerService.GetAllRepairsAsync();
            return Ok(result);
        }

        [HttpGet("repairmodification/applicationId")]
        public async Task<IActionResult> GetRepairByApplicationId(string applicationId)
        {
            var result = await _boilerService.GetRepairByApplicationIdAsync(WebUtility.UrlDecode(applicationId));

            if (result == null)
                return NotFound(new { message = "Repair application not found." });

            return Ok(result);
        }

        [HttpPost("repairmodification/update")]
        public async Task<IActionResult> UpdateRepair([FromQuery] string applicationId, [FromBody] UpdateBoilerRepairDto dto)
        {
            var userId = Guid.Parse(User.FindFirst("UserId")!.Value);

            await _boilerService.UpdateRepairAsync(WebUtility.UrlDecode(applicationId), dto, userId);

            return Ok(new { message = "Repair updated successfully." });
        }
    }
}
