using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.DTOs.CompetantpersonDtos;
using RajFabAPI.Models;
using RajFabAPI.Models.BoilerModels;
using RajFabAPI.Models.CompetentPerson;
using RajFabAPI.Services.Interface;
using System.Text.Json;
using static RajFabAPI.Constants.AppConstants;

namespace RajFabAPI.Services
{
    public class CompetantPersonEquipmentRegistartionService : ICompetantPersonEquipmentRegistartionService
    {
        private readonly ApplicationDbContext _dbcontext;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration? _config;
        private readonly IHttpContextAccessor? _httpContextAccessor;
        private readonly IPaymentService _paymentService;

        public CompetantPersonEquipmentRegistartionService(ApplicationDbContext dbcontext, IWebHostEnvironment environment, IPaymentService paymentService, IConfiguration? config = null, IHttpContextAccessor? httpContextAccessor = null)
        {
            _dbcontext = dbcontext;
            _environment = environment;
            _paymentService = paymentService;
            _config = config;
            _httpContextAccessor = httpContextAccessor;
        }

        private async Task<string> GenerateEquipmentRegistrationNoAsync()
        {
            var last = await _dbcontext.CompetentEquipmentRegistrations
                .Where(x => x.CompetentEquipmentRegistrationNo != null)
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.CompetentEquipmentRegistrationNo)
                .FirstOrDefaultAsync();

            int next = 1;

            if (!string.IsNullOrEmpty(last))
            {
                var number = last.Replace("CER-", "");

                if (int.TryParse(number, out int n))  
                    next = n + 1;
            }

            return $"CER-{next:D4}";
        }

        private async Task<string> GenerateEquipmentApplicationNumberAsync(string type)
        {
            var year = DateTime.Now.Year;

            string prefix = type switch
            {
                "new" => $"CE{year}/CIFB/",
                "amend" => $"CEAM{year}/CIFB/",
                _ => throw new Exception("Invalid equipment type")
            };

            var lastApp = await _dbcontext.CompetentEquipmentRegistrations
                .Where(x => x.ApplicationId.StartsWith(prefix))
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.ApplicationId)
                .FirstOrDefaultAsync();

            int nextNumber = 1;

            if (!string.IsNullOrEmpty(lastApp))
            {
                var lastNumberPart = lastApp.Split('/').Last();

                if (int.TryParse(lastNumberPart, out int lastNumber))
                    nextNumber = lastNumber + 1;
            }

            return $"{prefix}{nextNumber:D4}";
        }


        public async Task<string> SaveCompetentEquipmentAsync(  CreateCompetentEquipmentDto dto,   Guid userId,    string? type,  string? equipmentRegistrationNo) 
        {
            if (dto == null)
                throw new ArgumentNullException(nameof(dto));

            type = type?.ToLower() ?? "new";

            await using var tx = await _dbcontext.Database.BeginTransactionAsync();

            try
            {
             

                var competent = await _dbcontext.CompetentPersonRegistrations
                    .Where(x => x.CompetentRegistrationNo == dto.CompetentRegistrationNo)
                    .OrderByDescending(x => x.Version)
                    .FirstOrDefaultAsync();

                if (competent == null)
                    throw new Exception("Competent registration not found.");

                CompetentEquipmentRegistration? baseRecord = null;

               

                if (type == "amend")
                {
                    if (string.IsNullOrWhiteSpace(equipmentRegistrationNo))
                        throw new Exception("CompetentEquipmentRegistrationNo required.");

                    var pendingExists = await _dbcontext.CompetentEquipmentRegistrations
                        .AnyAsync(x => x.CompetentEquipmentRegistrationNo == equipmentRegistrationNo
                                    && x.Status == "Pending");

                    if (pendingExists)
                        throw new Exception("Previous amendment still pending.");

                    baseRecord = await _dbcontext.CompetentEquipmentRegistrations
                        .Where(x => x.CompetentEquipmentRegistrationNo == equipmentRegistrationNo
                                 && x.Status == "Approved")
                        .OrderByDescending(x => x.Version)
                        .FirstOrDefaultAsync();

                    if (baseRecord == null)
                        throw new Exception("Approved equipment record not found.");
                }


                var applicationNumber = await GenerateEquipmentApplicationNumberAsync(type);


                var finalRegistrationNo =
                    type == "amend"
                    ? baseRecord!.CompetentEquipmentRegistrationNo
                    : await GenerateEquipmentRegistrationNoAsync();

                

                var version =
                    type == "amend"
                    ? baseRecord!.Version + 0.1m
                    : 1.0m;

                

                var registration = new CompetentEquipmentRegistration
                {
                    Id = Guid.NewGuid(),
                    ApplicationId = applicationNumber,

                    CompetentEquipmentRegistrationNo = finalRegistrationNo,

                    CompetentRegistrationNo = dto.CompetentRegistrationNo,

                    Type = type,
                    Status = "Pending",

                    Version = version,

                    Amount = type == "new" ? 5000m : 100m,

                    RenewalYears = 1,
                    ValidUpto = DateTime.Now.AddYears(1),

                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _dbcontext.CompetentEquipmentRegistrations.Add(registration);

                _dbcontext.ApplicationHistories.Add(new ApplicationHistory
                {
                    ApplicationId = registration.ApplicationId,
                    ApplicationType = "Competent Person Equipment Registration",
                    Action = "Application Submitted",
                    PreviousStatus = null,
                    NewStatus = "Pending",
                    Comments = $"Competent Person Equipment {type} application submitted",
                    ActionBy = userId.ToString(),
                    ActionByName = "Applicant",
                    ActionDate = DateTime.Now
                });

                await _dbcontext.SaveChangesAsync();

                foreach (var item in dto.Equipments)
                {
                    var personExists = await _dbcontext.CompetantPersonDetails
                        .AnyAsync(x => x.Id == item.CompetentPersonId);

                    if (!personExists)
                        throw new Exception("Invalid CompetentPersonId.");

                    var equipment = new CompetentPersonEquipment
                    {
                        Id = Guid.NewGuid(),
                        EquipmentRegistrationId = registration.Id,
                        CompetentPersonId = item.CompetentPersonId,
                        EquipmentType = item.EquipmentType,
                        EquipmentName = item.EquipmentName,
                        IdentificationNumber = item.IdentificationNumber,
                        CalibrationCertificateNumber = item.CalibrationCertificateNumber,
                        DateOfCalibration = item.DateOfCalibration,
                        CalibrationValidity = item.CalibrationValidity,
                        CalibrationCertificatePath = item.CalibrationCertificatePath
                    };

                    _dbcontext.CompetentPersonEquipments.Add(equipment);
                }

                await _dbcontext.SaveChangesAsync();

                // Auto-generate all 3 PDFs (non-blocking)
                try { await GenerateCompetentEquipmentPdfAsync(registration.ApplicationId); } catch { }
                await BoilerAutoPdfHelper.GenerateObjectionAndCertificateAsync(
                    _dbcontext,
                    registration.ApplicationId,
                    registration.CompetentEquipmentRegistrationNo,
                    ApplicationTypeNames.CompetentPersonEquipment,
                    GenerateCompetentEquipmentObjectionAsync,
                    GenerateCompetentEquipmentCertificateAsync);

                if (type == "new")
                {
                    var module = await _dbcontext.Set<FormModule>()
                        .FirstOrDefaultAsync(m => m.Name == ApplicationTypeNames.CompetentPersonEquipment)
                        ?? throw new Exception("Competent Person Equipment module not found.");

                    var appReg = new ApplicationRegistration
                    {
                        Id = Guid.NewGuid().ToString(),
                        ModuleId = module.Id,
                        UserId = userId,
                        ApplicationId = registration.ApplicationId,
                        ApplicationRegistrationNumber = registration.ApplicationId,
                        CreatedDate = DateTime.Now,
                        UpdatedDate = DateTime.Now
                    };
                    _dbcontext.ApplicationRegistrations.Add(appReg);

                    _dbcontext.ApplicationHistories.Add(new ApplicationHistory
                    {
                        ApplicationId = registration.ApplicationId,
                        ApplicationType = module.Name,
                        Action = "Application Submitted",
                        PreviousStatus = null,
                        NewStatus = "Pending",
                        Comments = "Application Submitted and sent for payment",
                        ActionBy = userId.ToString(),
                        ActionByName = "Applicant",
                        ActionDate = DateTime.Now
                    });

                    await _dbcontext.SaveChangesAsync();
                    await tx.CommitAsync();

                    var user = await _dbcontext.Users
                        .AsNoTracking()
                        .FirstOrDefaultAsync(u => u.Id == userId)
                        ?? throw new Exception("User not found.");

                    return await _paymentService.ActionRequestPaymentRPP(
                        registration.Amount,
                        user.FullName,
                        user.Mobile,
                        user.Email,
                        user.Username,
                        "4157FE34BBAE3A958D8F58CCBFAD7",
                        "UWf6a7cDCP",
                        registration.ApplicationId!,
                        module.Id.ToString(),
                        userId.ToString()
                    );
                }

                await tx.CommitAsync();

                return registration.ApplicationId;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        // ─────────── PDF Generation ───────────

        private string BuildBaseUrl()
        {
            var ctx = _httpContextAccessor?.HttpContext;
            return _config?["BaseUrl"]
                ?? (ctx != null ? $"{ctx.Request.Scheme}://{ctx.Request.Host}" : "");
        }

        public async Task<string> GenerateCompetentEquipmentPdfAsync(string applicationId)
        {
            var entity = await _dbcontext.CompetentEquipmentRegistrations
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);
            if (entity == null) throw new Exception("Competent Equipment registration not found");

            var uploadPath = Path.Combine(_environment.WebRootPath, "competent-equipment-forms");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"ce_application_{entity.Id}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);
            var fileUrl = $"{BuildBaseUrl()}/competent-equipment-forms/{fileName}";

            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Application Info",
                    Rows = new List<(string, string?)>
                    {
                        ("Application Id", entity.ApplicationId),
                        ("Registration No", entity.CompetentEquipmentRegistrationNo),
                        ("Competent Registration No", entity.CompetentRegistrationNo),
                        ("Type", entity.Type),
                        ("Status", entity.Status),
                        ("Valid Upto", entity.ValidUpto?.ToString("dd/MM/yyyy"))
                    }
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "Form-CE1",
                "(See Indian Boilers Act, 1923)",
                "Application for Competent Person Equipment Registration",
                entity.ApplicationId ?? "-", entity.CreatedAt, sections);

            entity.ApplicationPDFUrl = fileUrl;
            await _dbcontext.SaveChangesAsync();
            return fileUrl;
        }

        public Task<string> GenerateCompetentEquipmentObjectionAsync(BoilerObjectionLetterDto dto, string applicationId)
        {
            var safeId = (dto.ApplicationId ?? applicationId).Replace("/", "_").Replace("\\", "_");
            var uploadPath = Path.Combine(_environment.WebRootPath, "boiler-objection-letters");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"ce_objection_{safeId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);
            var fileUrl = $"{BuildBaseUrl()}/boiler-objection-letters/{fileName}";

            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Objections",
                    Rows = (dto.Objections ?? new List<string>())
                        .Select((o, i) => ($"{i + 1}.", (string?)o)).ToList()
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "CE Objection Letter",
                "(See Indian Boilers Act, 1923)", "Competent Equipment - Objection Letter",
                dto.ApplicationId ?? "-", dto.Date, sections);

            return Task.FromResult(fileUrl);
        }

        public async Task<string> GenerateCompetentEquipmentCertificateAsync(string applicationId, string postName, string userName)
        {
            var entity = await _dbcontext.CompetentEquipmentRegistrations
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);
            if (entity == null) throw new Exception("Competent Equipment registration not found");

            var safeId = (entity.ApplicationId ?? applicationId).Replace("/", "_").Replace("\\", "_");
            var uploadPath = Path.Combine(_environment.WebRootPath, "certificates");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"ce_certificate_{safeId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);
            var fileUrl = $"{BuildBaseUrl()}/certificates/{fileName}";

            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Certificate Details",
                    Rows = new List<(string, string?)>
                    {
                        ("Application Id", entity.ApplicationId),
                        ("Registration No", entity.CompetentEquipmentRegistrationNo),
                        ("Valid Upto", entity.ValidUpto?.ToString("dd/MM/yyyy")),
                        ("Issued By", $"{userName} ({postName})"),
                        ("Issued On", DateTime.Now.ToString("dd/MM/yyyy"))
                    }
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "CE Certificate",
                "(See Indian Boilers Act, 1923)",
                "Competent Equipment Registration Certificate",
                entity.ApplicationId ?? "-", DateTime.Now, sections);

            return fileUrl;
        }



        public async Task<CompetentEquipmentDetailsDto?> GetByApplicationIdAsync(string applicationId)
        {
            var x = await _dbcontext.CompetentEquipmentRegistrations
                .FirstOrDefaultAsync(a => a.ApplicationId == applicationId);

            if (x == null)
                return null;

            var equipments = await _dbcontext.CompetentPersonEquipments
                .Where(e => e.EquipmentRegistrationId == x.Id)
                .ToListAsync();
            
            var personId = equipments
                .Select(e => e.CompetentPersonId)
                .FirstOrDefault();

            // 👇 Fetch that person
            var person = await _dbcontext.CompetantPersonDetails
                .FirstOrDefaultAsync(e => e.Id == personId);

            var applicationHistory = await _dbcontext.ApplicationHistories
                .AsNoTracking()
                .Where(h => h.ApplicationId == applicationId)
                .OrderByDescending(h => h.ActionDate)
                .ToListAsync();

            var transactionHistory = await _dbcontext.Set<Transaction>()
                .AsNoTracking()
                .Where(t => t.ApplicationId == applicationId)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            var objectionLetter = await _dbcontext.ApplicationObjectionLetters
                .Where(o => o.ApplicationId == applicationId)
                .OrderByDescending(o => o.CreatedDate)
                .FirstOrDefaultAsync();

            var certificate = await _dbcontext.Certificates
                .Where(c => c.ApplicationId == applicationId)
                .OrderByDescending(c => c.IssuedAt)
                .FirstOrDefaultAsync();

            return new CompetentEquipmentDetailsDto
            {
                ApplicationId = x.ApplicationId,
                CompetentRegistrationNo = x.CompetentRegistrationNo,
                CompetentEquipmentRegistrationNo = x.CompetentEquipmentRegistrationNo,
                CompetentPersonDetails = person == null ? null : new CompetentPersonDto
                {
                    Id = person.Id,
                    Name = person.Name,
                    Email = person.Email,

                    // Name = p.Name,
                    FatherName = person.FatherName,

                    DOB = person.DOB,
                    Address = person.Address,

                    Mobile = person.Mobile,

                    Experience = person.Experience,
                    Qualification = person.Qualification,
                    Engineering = person.Engineering,

                    PhotoPath = person.PhotoPath,
                    SignPath = person.SignPath,
                    AttachmentPath = person.AttachmentPath
                },
                Type = x.Type,
                Status = x.Status,
                Version = x.Version,
                ValidUpto = x.ValidUpto,

                Equipments = equipments.Select(e => new CompetentEquipmentDto
                {
                    CompetentPersonId = e.CompetentPersonId,

                    EquipmentType = e.EquipmentType,
                    EquipmentName = e.EquipmentName,
                    IdentificationNumber = e.IdentificationNumber,
                    CalibrationCertificateNumber = e.CalibrationCertificateNumber,
                    DateOfCalibration = e.DateOfCalibration,
                    CalibrationValidity = e.CalibrationValidity,
                    CalibrationCertificatePath = e.CalibrationCertificatePath
                }).ToList(),

                ApplicationHistory = applicationHistory,
                TransactionHistory = transactionHistory,

                ApplicationPDFUrl = x.ApplicationPDFUrl,
                ObjectionLetterUrl = objectionLetter?.FileUrl,
                CertificateUrl = certificate?.CertificateUrl
            };
        }

        public async Task<CompetentEquipmentDetailsDto?> GetLatestApprovedByRegistrationNoAsync(string registrationNo)
        {
            if (string.IsNullOrWhiteSpace(registrationNo))
                throw new ArgumentException("CompetentEquipmentRegistrationNo required.");

            var latest = await _dbcontext.CompetentEquipmentRegistrations
                .Where(x => x.CompetentEquipmentRegistrationNo == registrationNo)
                .OrderByDescending(x => x.Version)
                .FirstOrDefaultAsync();

            if (latest == null)
                return null;

            if (!latest.Status.Equals("Approved", StringComparison.OrdinalIgnoreCase))
                return null;

            var equipments = await _dbcontext.CompetentPersonEquipments
                .Where(e => e.EquipmentRegistrationId == latest.Id)
                .ToListAsync();

            return new CompetentEquipmentDetailsDto
            {
                ApplicationId = latest.ApplicationId,
                CompetentRegistrationNo = latest.CompetentRegistrationNo,
                CompetentEquipmentRegistrationNo = latest.CompetentEquipmentRegistrationNo,

                Type = latest.Type,
                Status = latest.Status,
                Version = latest.Version,
                ValidUpto = latest.ValidUpto,

                Equipments = equipments.Select(e => new CompetentEquipmentDto
                {
                    CompetentPersonId = e.CompetentPersonId,
                    EquipmentType = e.EquipmentType,
                    EquipmentName = e.EquipmentName,
                    IdentificationNumber = e.IdentificationNumber,
                    CalibrationCertificateNumber = e.CalibrationCertificateNumber,
                    DateOfCalibration = e.DateOfCalibration,
                    CalibrationValidity = e.CalibrationValidity,
                    CalibrationCertificatePath = e.CalibrationCertificatePath
                }).ToList()
            };
        }

        public async Task<List<CompetentEquipmentDetailsDto>> GetAllAsync()
        {
            var records = await _dbcontext.CompetentEquipmentRegistrations
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            var result = new List<CompetentEquipmentDetailsDto>();

            foreach (var x in records)
            {
                var equipments = await _dbcontext.CompetentPersonEquipments
                    .Where(e => e.EquipmentRegistrationId == x.Id)
                    .ToListAsync();

                result.Add(new CompetentEquipmentDetailsDto
                {
                    ApplicationId = x.ApplicationId,
                    CompetentRegistrationNo = x.CompetentRegistrationNo,
                    CompetentEquipmentRegistrationNo = x.CompetentEquipmentRegistrationNo,

                    Type = x.Type,
                    Status = x.Status,
                    Version = x.Version,
                    ValidUpto = x.ValidUpto,

                    Equipments = equipments.Select(e => new CompetentEquipmentDto
                    {
                        CompetentPersonId = e.CompetentPersonId,
                        EquipmentType = e.EquipmentType,
                        EquipmentName = e.EquipmentName,
                        IdentificationNumber = e.IdentificationNumber,
                        CalibrationCertificateNumber = e.CalibrationCertificateNumber,
                        DateOfCalibration = e.DateOfCalibration,
                        CalibrationValidity = e.CalibrationValidity,
                        CalibrationCertificatePath = e.CalibrationCertificatePath
                    }).ToList()
                });
            }

            return result;
        }
    }
}