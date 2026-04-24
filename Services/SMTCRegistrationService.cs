using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.Models;
using RajFabAPI.Services.Interface;
using System.Text.Json;
using static RajFabAPI.Constants.AppConstants;

namespace RajFabAPI.Services
{
    public class SMTCRegistrationService: ISMTCRegistrationService
    {
        private readonly ApplicationDbContext _dbcontext;
        private readonly IWebHostEnvironment _environment;
        private readonly IPaymentService _paymentService;
        private readonly IConfiguration _config;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public SMTCRegistrationService(ApplicationDbContext context, IWebHostEnvironment environment, IPaymentService paymentService, IConfiguration config, IHttpContextAccessor httpContextAccessor)
        {
            _dbcontext = context;
            _environment = environment;
            _paymentService = paymentService;
            _config = config;
            _httpContextAccessor = httpContextAccessor;
        }



        private async Task<string> GenerateSMTCApplicationNumberAsync(string type)
        {
            var year = DateTime.Now.Year;

            string prefix = type switch
            {
                "new" => $"SMTC{year}/CIFB/",
                "amend" => $"SMTCAM{year}/CIFB/",
                "renew" => $"SMTCRN{year}/CIFB/",
                _ => throw new Exception("Invalid type")
            };

            var last = await _dbcontext.SMTCRegistrations
                .Where(x => x.ApplicationId.StartsWith(prefix))
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.ApplicationId)
                .FirstOrDefaultAsync();

            int next = 1;

            if (last != null)
            {
                var num = last.Split('/').Last();
                int.TryParse(num, out next);
                next++;
            }

            return $"{prefix}{next:D4}";
        }


        private async Task<string> GenerateSMTCRegistrationNoAsync()
        {
            var last = await _dbcontext.SMTCRegistrations
                .Where(x => x.SMTCRegistrationNo != null)
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.SMTCRegistrationNo)
                .FirstOrDefaultAsync();

            int next = 1;

            if (last != null)
            {
                var num = last.Split('-').Last();
                int.TryParse(num, out next);
                next++;
            }

            return $"SMTC-{next:D4}";
        }

        public async Task<string> SaveSMTCAsync(  CreateSMTCRegistrationDto dto,   Guid userId,   string? type,    string? smtcRegistrationNo)
        {
            if (dto == null)
                throw new ArgumentNullException(nameof(dto));

            type = type?.ToLower() ?? "new";

            await using var tx = await _dbcontext.Database.BeginTransactionAsync();

            try
            {
                SMTCRegistration? baseRecord = null;

                if (type == "amend")
                {
                    if (string.IsNullOrWhiteSpace(smtcRegistrationNo))
                        throw new Exception("SMTCRegistrationNo required.");

                    var pendingExists = await _dbcontext.SMTCRegistrations
                        .AnyAsync(x => x.SMTCRegistrationNo == smtcRegistrationNo
                                    && x.Status == "Pending");

                    if (pendingExists)
                        throw new Exception("Previous amendment still pending.");

                    baseRecord = await _dbcontext.SMTCRegistrations
                        .Where(x => x.SMTCRegistrationNo == smtcRegistrationNo
                                 && x.Status == "Approved")
                        .OrderByDescending(x => x.Version)
                        .FirstOrDefaultAsync();

                    if (baseRecord == null)
                        throw new Exception("Approved record not found.");
                }

               

                var applicationNumber = await GenerateSMTCApplicationNumberAsync(type);

                var finalRegistrationNo =
                    type == "amend"
                    ? baseRecord!.SMTCRegistrationNo
                    : await GenerateSMTCRegistrationNoAsync();

                var version =
                    type == "amend"
                    ? baseRecord!.Version + 0.1m
                    : 1.0m;

                

                var registration = new SMTCRegistration
                {
                    Id = Guid.NewGuid(),

                    ApplicationId = applicationNumber,

                    SMTCRegistrationNo = finalRegistrationNo,

                    FactoryRegistrationNo = dto.GetFactoryRegistrationNo(),

                    TrainingCenterAvailable = dto.GetTrainingCenterAvailable(),

                    SeatingCapacity = dto.GetSeatingCapacity(),

                    TrainingCenterPhotoPath = dto.GetTrainingCenterPhotoPath(),

                    AudioVideoFacility = dto.GetAudioVideoFacility(),

                    Comments = dto.GetComments(),

                    Type = type,

                    Status = "Pending",

                    Version = version,

                    ValidUpto = DateTime.Now.AddYears(1),

                    Amount = type == "new" ? 5000m : 100m,

                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _dbcontext.SMTCRegistrations.Add(registration);

                await _dbcontext.SaveChangesAsync();

               

                foreach (var trainer in dto.Trainers)
                {
                    var trainerEntity = new SMTCTrainerDetail
                    {
                        Id = Guid.NewGuid(),

                        SMTCRegistrationId = registration.Id,

                        TrainerName = trainer.TrainerName,

                        TotalYearsExperience = trainer.TotalYearsExperience,

                        Mobile = trainer.Mobile,

                        PhotoPath = trainer.PhotoPath,

                        DegreeDocumentPath = trainer.DegreeDocumentPath
                    };

                    _dbcontext.SMTCTrainerDetails.Add(trainerEntity);

                    await _dbcontext.SaveChangesAsync();

                   

                    if (trainer.EducationDetails != null && trainer.EducationDetails.Any())
                    {
                        foreach (var edu in trainer.EducationDetails)
                        {
                            var education = new SMTCTrainerEducationDetail
                            {
                                Id = Guid.NewGuid(),

                                TrainerId = trainerEntity.Id,

                                EducationType = edu.EducationType,

                                Course = edu.Course,

                                Degree = edu.Degree,

                                UniversityCollege = edu.UniversityCollege,

                                PassingYear = edu.PassingYear,

                                Specialization = edu.Specialization
                            };

                            _dbcontext.SMTCTrainerEducationDetails.Add(education);
                        }
                    }
                }

                await _dbcontext.SaveChangesAsync();

                // Auto-generate all 3 PDFs (non-blocking)
                try { await GenerateSmtcPdfAsync(registration.ApplicationId); } catch { }
                await BoilerAutoPdfHelper.GenerateObjectionAndCertificateAsync(
                    _dbcontext,
                    registration.ApplicationId,
                    registration.SMTCRegistrationNo,
                    ApplicationTypeNames.SMTCRegistration,
                    GenerateObjectionLetter,
                    GenerateCertificatePdfAsync);

                if (type == "new")
                {
                    var module = await _dbcontext.Set<FormModule>()
                        .FirstOrDefaultAsync(m => m.Name == ApplicationTypeNames.SMTCRegistration)
                        ?? throw new Exception("SMTC Registration module not found.");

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

                    var appHistory = new ApplicationHistory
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
                    };
                    _dbcontext.ApplicationHistories.Add(appHistory);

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

        public async Task<SMTCRegistrationDetailsDto?> GetByApplicationIdAsync(string applicationId)
        {
            var x = await _dbcontext.SMTCRegistrations
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.ApplicationId == applicationId);

            if (x == null)
                return null;

            var trainers = await _dbcontext.SMTCTrainerDetails
                .AsNoTracking()
                .Where(t => t.SMTCRegistrationId == x.Id)
                .ToListAsync();

            var education = await (
                from e in _dbcontext.SMTCTrainerEducationDetails.AsNoTracking()
                join t in _dbcontext.SMTCTrainerDetails.AsNoTracking()
                    on e.TrainerId equals t.Id
                where t.SMTCRegistrationId == x.Id
                select e
            ).ToListAsync();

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

            return new SMTCRegistrationDetailsDto
            {
                ApplicationId = x.ApplicationId,
                SMTCRegistrationNo = x.SMTCRegistrationNo,
                FactoryRegistrationNo = x.FactoryRegistrationNo,

                TrainingCenterAvailable = x.TrainingCenterAvailable,
                SeatingCapacity = x.SeatingCapacity,
                TrainingCenterPhotoPath = x.TrainingCenterPhotoPath,
                AudioVideoFacility = x.AudioVideoFacility,
                Comments = x.Comments,

                Type = x.Type,
                Status = x.Status,
                Version = x.Version,
                ValidUpto = x.ValidUpto,

                Trainers = trainers.Select(t => new SMTCTrainerDto
                {
                    TrainerName = t.TrainerName,
                    TotalYearsExperience = t.TotalYearsExperience,
                    Mobile = t.Mobile,
                    PhotoPath = t.PhotoPath,
                    DegreeDocumentPath = t.DegreeDocumentPath,

                    EducationDetails = education
                        .Where(e => e.TrainerId == t.Id)
                        .Select(e => new SMTCEducationDto
                        {
                            EducationType = e.EducationType,
                            Course = e.Course,
                            Degree = e.Degree,
                            UniversityCollege = e.UniversityCollege,
                            PassingYear = e.PassingYear,
                            Specialization = e.Specialization
                        }).ToList()
                }).ToList(),

                ApplicationHistory = applicationHistory,
                TransactionHistory = transactionHistory,

                ApplicationPDFUrl = x.ApplicationPDFUrl,
                ObjectionLetterUrl = objectionLetter?.FileUrl,
                CertificateUrl = certificate?.CertificateUrl
            };
        }

        public async Task<SMTCRegistrationDetailsDto?> GetLatestApprovedByRegistrationNoAsync(string registrationNo)
        {
            if (string.IsNullOrWhiteSpace(registrationNo))
                throw new ArgumentException("SMTCRegistrationNo required.");

            var latest = await _dbcontext.SMTCRegistrations
                .Where(x => x.SMTCRegistrationNo == registrationNo)
                .OrderByDescending(x => x.Version)
                .FirstOrDefaultAsync();

            if (latest == null)
                return null;

            if (!string.Equals(latest.Status, "Approved", StringComparison.OrdinalIgnoreCase))
                return null;

            var transactionHistory = await _dbcontext.Set<Transaction>()
                .AsNoTracking()
                .Where(t => t.ApplicationId == latest.ApplicationId)
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            var applicationHistory = await _dbcontext.ApplicationHistories
                .AsNoTracking()
                .Where(h => h.ApplicationId == latest.ApplicationId)
                .OrderByDescending(h => h.ActionDate)
                .ToListAsync();

            var trainers = await _dbcontext.SMTCTrainerDetails
                .Where(t => t.SMTCRegistrationId == latest.Id)
                .ToListAsync();

            var trainerIds = trainers.Select(t => t.Id).ToList();

            var education = await (
      from e in _dbcontext.SMTCTrainerEducationDetails
      join t in _dbcontext.SMTCTrainerDetails
          on e.TrainerId equals t.Id
      where t.SMTCRegistrationId == latest.Id
      select e
  ).ToListAsync();

            return new SMTCRegistrationDetailsDto
            {
                ApplicationId = latest.ApplicationId,
                SMTCRegistrationNo = latest.SMTCRegistrationNo,
                FactoryRegistrationNo = latest.FactoryRegistrationNo,

                TrainingCenterAvailable = latest.TrainingCenterAvailable,
                SeatingCapacity = latest.SeatingCapacity,
                TrainingCenterPhotoPath = latest.TrainingCenterPhotoPath,
                AudioVideoFacility = latest.AudioVideoFacility,
                Comments = latest.Comments,

                Type = latest.Type,
                Status = latest.Status,
                Version = latest.Version,
                ValidUpto = latest.ValidUpto,

                Trainers = trainers.Select(t => new SMTCTrainerDto
                {
                    TrainerName = t.TrainerName,
                    TotalYearsExperience = t.TotalYearsExperience,
                    Mobile = t.Mobile,
                    PhotoPath = t.PhotoPath,
                    DegreeDocumentPath = t.DegreeDocumentPath,

                    EducationDetails = education
                        .Where(e => e.TrainerId == t.Id)
                        .Select(e => new SMTCEducationDto
                        {
                            EducationType = e.EducationType,
                            Course = e.Course,
                            Degree = e.Degree,
                            UniversityCollege = e.UniversityCollege,
                            PassingYear = e.PassingYear,
                            Specialization = e.Specialization
                        }).ToList()
                }).ToList(),
                ApplicationHistory = applicationHistory,
                TransactionHistory = transactionHistory
            };
        }

        public async Task<List<SMTCRegistrationDetailsDto>> GetAllAsync()
        {
            var records = await _dbcontext.SMTCRegistrations
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            var trainers = await _dbcontext.SMTCTrainerDetails.ToListAsync();
            var education = await _dbcontext.SMTCTrainerEducationDetails.ToListAsync();

            var appIds = records.Select(r => r.ApplicationId).Where(id => !string.IsNullOrEmpty(id)).ToList();

            var transactions = appIds.Any()
                ? await _dbcontext.Set<Transaction>().AsNoTracking()
                    .Where(t => appIds.Contains(t.ApplicationId))
                    .OrderByDescending(t => t.CreatedAt).ToListAsync()
                : new List<Transaction>();

            var histories = appIds.Any()
                ? await _dbcontext.ApplicationHistories.AsNoTracking()
                    .Where(h => appIds.Contains(h.ApplicationId))
                    .OrderByDescending(h => h.ActionDate).ToListAsync()
                : new List<ApplicationHistory>();

            var txnLookup = transactions.ToLookup(t => t.ApplicationId);
            var histLookup = histories.ToLookup(h => h.ApplicationId);

            var result = new List<SMTCRegistrationDetailsDto>();

            foreach (var x in records)
            {
                var registrationTrainers = trainers
                    .Where(t => t.SMTCRegistrationId == x.Id)
                    .ToList();

                result.Add(new SMTCRegistrationDetailsDto
                {
                    ApplicationId = x.ApplicationId,
                    SMTCRegistrationNo = x.SMTCRegistrationNo,
                    FactoryRegistrationNo = x.FactoryRegistrationNo,

                    TrainingCenterAvailable = x.TrainingCenterAvailable,
                    SeatingCapacity = x.SeatingCapacity,
                    TrainingCenterPhotoPath = x.TrainingCenterPhotoPath,
                    AudioVideoFacility = x.AudioVideoFacility,
                    Comments = x.Comments,

                    Type = x.Type,
                    Status = x.Status,
                    Version = x.Version,
                    ValidUpto = x.ValidUpto,

                    Trainers = registrationTrainers.Select(t => new SMTCTrainerDto
                    {
                        TrainerName = t.TrainerName,
                        TotalYearsExperience = t.TotalYearsExperience,
                        Mobile = t.Mobile,
                        PhotoPath = t.PhotoPath,
                        DegreeDocumentPath = t.DegreeDocumentPath,

                        EducationDetails = education
                            .Where(e => e.TrainerId == t.Id)
                            .Select(e => new SMTCEducationDto
                            {
                                EducationType = e.EducationType,
                                Course = e.Course,
                                Degree = e.Degree,
                                UniversityCollege = e.UniversityCollege,
                                PassingYear = e.PassingYear,
                                Specialization = e.Specialization
                            }).ToList()
                    }).ToList(),
                    ApplicationHistory = !string.IsNullOrEmpty(x.ApplicationId) ? histLookup[x.ApplicationId].ToList() : new(),
                    TransactionHistory = !string.IsNullOrEmpty(x.ApplicationId) ? txnLookup[x.ApplicationId].ToList() : new()
                });
            }

            return result;
        }

        public async Task<string> GenerateSmtcPdfAsync(string applicationId)
        {
            var entity = await _dbcontext.SMTCRegistrations
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);
            if (entity == null) throw new Exception("SMTC application not found");

            var httpContext = _httpContextAccessor?.HttpContext;
            var baseUrl = _config?["BaseUrl"]
                          ?? (httpContext != null ? $"{httpContext.Request.Scheme}://{httpContext.Request.Host}" : "");

            var uploadPath = Path.Combine(_environment.WebRootPath, "smtc-forms");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"smtc_application_{entity.Id}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);
            var fileUrl = $"{baseUrl}/smtc-forms/{fileName}";

            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Application Info",
                    Rows = new List<(string, string?)>
                    {
                        ("Application Id", entity.ApplicationId),
                        ("Registration No", entity.SMTCRegistrationNo),
                        ("Type", entity.Type),
                        ("Status", entity.Status)
                    }
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "Form-SMTC1",
                "(See Indian Boilers Act, 1923)",
                "Application for SMTC Registration",
                entity.ApplicationId ?? "-", entity.CreatedAt, sections);

            entity.ApplicationPDFUrl = fileUrl;
            await _dbcontext.SaveChangesAsync();
            return fileUrl;
        }

        public async Task<string> GenerateObjectionLetter(BoilerObjectionLetterDto dto, string registrationId)
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));

            var httpContext = _httpContextAccessor?.HttpContext;
            var baseUrl = _config?["BaseUrl"]
                          ?? (httpContext != null ? $"{httpContext.Request.Scheme}://{httpContext.Request.Host}" : "");

            var safeId = (dto.ApplicationId ?? registrationId).Replace("/", "_").Replace("\\", "_");
            var uploadPath = Path.Combine(_environment.WebRootPath, "boiler-objection-letters");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"smtc_objection_{safeId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);
            var fileUrl = $"{baseUrl}/boiler-objection-letters/{fileName}";

            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Objection Letter",
                    Rows = new List<(string, string?)>
                    {
                        ("Application Id", dto.ApplicationId),
                        ("Registration No", dto.BoilerRegistrationNo),
                        ("Owner", dto.OwnerName),
                        ("Subject", "SMTC Registration")
                    }
                },
                new PdfSection
                {
                    Title = "Objections",
                    Rows = (dto.Objections ?? new List<string>())
                        .Select((o, i) => ($"{i + 1}.", (string?)o))
                        .ToList()
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "SMTC Objection Letter",
                "(See Indian Boilers Act, 1923)", "SMTC - Objection Letter",
                dto.ApplicationId ?? "-", dto.Date, sections);

            await Task.CompletedTask;
            return fileUrl;
        }

        public async Task<string> GenerateCertificatePdfAsync(string applicationId, string inspectorDesignation, string inspectorName)
        {
            var entity = await _dbcontext.SMTCRegistrations
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);
            if (entity == null) throw new Exception("SMTC application not found");

            var httpContext = _httpContextAccessor?.HttpContext;
            var baseUrl = _config?["BaseUrl"]
                          ?? (httpContext != null ? $"{httpContext.Request.Scheme}://{httpContext.Request.Host}" : "");

            var safeId = (entity.ApplicationId ?? applicationId).Replace("/", "_").Replace("\\", "_");
            var uploadPath = Path.Combine(_environment.WebRootPath, "certificates");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"smtc_certificate_{safeId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);
            var fileUrl = $"{baseUrl}/certificates/{fileName}";

            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Certificate Details",
                    Rows = new List<(string, string?)>
                    {
                        ("Application Id", entity.ApplicationId),
                        ("Registration No", entity.SMTCRegistrationNo),
                        ("Issued By", $"{inspectorName} ({inspectorDesignation})"),
                        ("Issued On", DateTime.Now.ToString("dd/MM/yyyy"))
                    }
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "SMTC Certificate",
                "(See Indian Boilers Act, 1923)",
                "SMTC Registration Certificate",
                entity.ApplicationId ?? "-", DateTime.Now, sections);

            return fileUrl;
        }

    }

}