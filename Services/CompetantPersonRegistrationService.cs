using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.DTOs.CompetantpersonDtos;
using RajFabAPI.Models;
using RajFabAPI.Models.CompetentPerson;
using RajFabAPI.Services.Interface;
using static RajFabAPI.Constants.AppConstants;

namespace RajFabAPI.Services
{
    public class CompetantPersonRegistartionService : ICompetantPersonRegistartionService
    {
        private readonly ApplicationDbContext _dbcontext;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration? _config;
        private readonly IHttpContextAccessor? _httpContextAccessor;
        private readonly IPaymentService _paymentService;

        public CompetantPersonRegistartionService(ApplicationDbContext dbcontext, IWebHostEnvironment environment, IPaymentService paymentService, IConfiguration? config = null, IHttpContextAccessor? httpContextAccessor = null)
        {
            _dbcontext = dbcontext;
            _environment = environment;
            _paymentService = paymentService;
            _config = config;
            _httpContextAccessor = httpContextAccessor;
        }

        private async Task<string> GenerateCompetentRegistrationNoAsync()
        {
            var last = await _dbcontext.CompetentPersonRegistrations
                .Where(x => x.CompetentRegistrationNo != null)
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.CompetentRegistrationNo)
                .FirstOrDefaultAsync();

            int next = 1;

            if (last != null)
            {
                var num = last.Split('-').Last();
                if (int.TryParse(num, out int n))
                    next = n + 1;
            }

            return $"CPR-{next:D4}";
        }

        private async Task<string> GenerateApplicationNumberAsync(string type)
        {
            var year = DateTime.Now.Year;

            string prefix = type switch
            {
                "new" => $"CP{year}/CIFB/",
                "amend" => $"CPA{year}/CIFB/",
                "renew" => $"CPR{year}/CIFB/",
                _ => throw new Exception("Invalid application type")
            };

            var last = await _dbcontext.CompetentPersonRegistrations
                .Where(x => x.ApplicationId.StartsWith(prefix))
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.ApplicationId)
                .FirstOrDefaultAsync();

            int next = 1;

            if (last != null)
            {
                var lastNo = last.Split('/').Last();
                if (int.TryParse(lastNo, out int num))
                    next = num + 1;
            }

            return $"{prefix}{next:D4}";
        }
        public async Task<string> SaveCompetentPersonAsync(CreateCompetentRegistrationDto dto, Guid userId, string? type, string? competentRegistrationNo)
        {
            if (dto == null)
                throw new ArgumentNullException(nameof(dto));

            type = type?.ToLower() ?? "new";

            await using var tx = await _dbcontext.Database.BeginTransactionAsync();

            try
            {
                CompetentPersonRegistration? baseRecord = null;

                bool isAmend = type == "amend";


                if (isAmend)
                {
                    if (string.IsNullOrWhiteSpace(competentRegistrationNo))
                        throw new Exception("CompetentRegistrationNo required for amendment.");

                    var pendingExists = await _dbcontext.CompetentPersonRegistrations
                        .AnyAsync(x => x.CompetentRegistrationNo == competentRegistrationNo
                                    && x.Status == "Pending");

                    if (pendingExists)
                        throw new Exception("Previous amendment is still pending.");

                    baseRecord = await _dbcontext.CompetentPersonRegistrations
                        .Where(x => x.CompetentRegistrationNo == competentRegistrationNo
                                 && x.Status == "Approved")
                        .OrderByDescending(x => x.Version)
                        .FirstOrDefaultAsync();

                    if (baseRecord == null)
                        throw new Exception("Approved registration not found.");
                }



                var applicationNumber = await GenerateApplicationNumberAsync(type);

                var finalRegistrationNo =
                    isAmend
                        ? baseRecord!.CompetentRegistrationNo
                        : await GenerateCompetentRegistrationNoAsync();

                var version =
                    isAmend
                        ? baseRecord!.Version + 0.1m
                        : 1.0m;


                var renewalYears = 1;

                var validUpto = DateTime.Now.AddYears(renewalYears);




                var registration = new CompetentPersonRegistration
                {
                    Id = Guid.NewGuid(),
                    ApplicationId = applicationNumber,
                    CompetentRegistrationNo = finalRegistrationNo,

                    RegistrationType = dto.RegistrationType,
                    Type = type,

                    Status = "Pending",

                    Version = version,

                    Amount = type == "new" ? 5000m : 100m,

                    RenewalYears = renewalYears,
                    ValidUpto = validUpto,

                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                _dbcontext.CompetentPersonRegistrations.Add(registration);

                _dbcontext.ApplicationHistories.Add(new ApplicationHistory
                {
                    ApplicationId = registration.ApplicationId,
                    ApplicationType = "Competent Person Registration",
                    Action = "Application Submitted",
                    PreviousStatus = null,
                    NewStatus = "Pending",
                    Comments = $"Competent Person {type} application submitted",
                    ActionBy = userId.ToString(),
                    ActionByName = "Applicant",
                    ActionDate = DateTime.Now
                });

                await _dbcontext.SaveChangesAsync();



                if (dto.RegistrationType == "Institution" && dto.CompEstablishment != null)
                {
                    var establishment = new CompetantEstablishmentDetail
                    {
                        Id = Guid.NewGuid(),
                        RegistrationId = registration.Id,

                        EstablishmentName = dto.CompEstablishment.EstablishmentName,

                        Email = dto.CompEstablishment.Email,
                        Mobile = dto.CompEstablishment.Mobile,
                        Telephone = dto.CompEstablishment.Telephone,

                        AddressLine1 = dto.CompEstablishment.AddressLine1,
                        AddressLine2 = dto.CompEstablishment.AddressLine2,

                        DistrictId = dto.CompEstablishment.DistrictId,
                        TehsilId = dto.CompEstablishment.TehsilId,
                        SdoId = dto.CompEstablishment.SdoId,

                        Area = dto.CompEstablishment.Area,
                        Pincode = dto.CompEstablishment.Pincode
                    };

                    _dbcontext.CompetantEstablishmentDetails.Add(establishment);
                }



                if (dto.CompOccupier != null)
                {
                    var occupier = new CompetantOccupierDetail
                    {
                        Id = Guid.NewGuid(),
                        RegistrationId = registration.Id,

                        Name = dto.CompOccupier.Name,
                        Designation = dto.CompOccupier.Designation,
                        Relation = dto.CompOccupier.Relation,

                        AddressLine1 = dto.CompOccupier.AddressLine1,
                        AddressLine2 = dto.CompOccupier.AddressLine2,

                        DistrictId = dto.CompOccupier.DistrictId,
                        TehsilId = dto.CompOccupier.TehsilId,
                        SdoId = dto.CompOccupier.SdoId,

                        City = dto.CompOccupier.City,
                        Pincode = dto.CompOccupier.Pincode,

                        Email = dto.CompOccupier.Email,
                        Mobile = dto.CompOccupier.Mobile,
                        Telephone = dto.CompOccupier.Telephone
                    };

                    _dbcontext.CompetantOccupierDetails.Add(occupier);
                }



                if (dto.Persons != null && dto.Persons.Any())
                {
                    foreach (var p in dto.Persons)
                    {
                        var person = new CompetantPersonDetail
                        {
                            Id = Guid.NewGuid(),
                            RegistrationId = registration.Id,

                            Name = p.Name,
                            FatherName = p.FatherName,

                            DOB = p.DOB,
                            Address = p.Address,

                            Email = p.Email,
                            Mobile = p.Mobile,

                            Experience = p.Experience,

                            Qualification = p.Qualification,
                            Engineering = p.Engineering,

                            PhotoPath = p.PhotoPath,
                            SignPath = p.SignPath,
                            AttachmentPath = p.AttachmentPath
                        };

                        _dbcontext.CompetantPersonDetails.Add(person);
                    }
                }

                await _dbcontext.SaveChangesAsync();

                // Auto-generate all 3 PDFs (non-blocking)
                try { await GenerateCompetentPersonPdfAsync(registration.ApplicationId); } catch { }
                await BoilerAutoPdfHelper.GenerateObjectionAndCertificateAsync(
                    _dbcontext,
                    registration.ApplicationId,
                    registration.CompetentRegistrationNo,
                    ApplicationTypeNames.CompetentPersonRegistration,
                    GenerateCompetentPersonObjectionAsync,
                    GenerateCompetentPersonCertificateAsync,
                    ownerName: dto.CompOccupier?.Name ?? dto.CompEstablishment?.EstablishmentName ?? "Applicant",
                    address: dto.CompOccupier?.AddressLine1 ?? dto.CompEstablishment?.AddressLine1 ?? "-");

                if (type == "new")
                {
                    var module = await _dbcontext.Set<FormModule>()
                        .FirstOrDefaultAsync(m => m.Name == ApplicationTypeNames.CompetentPersonRegistration)
                        ?? throw new Exception("Competent Person Registration module not found.");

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

        // ─────────── PDF Generation (Application / Objection / Certificate) ───────────

        private string BuildBaseUrl()
        {
            var ctx = _httpContextAccessor?.HttpContext;
            return _config?["BaseUrl"]
                ?? (ctx != null ? $"{ctx.Request.Scheme}://{ctx.Request.Host}" : "");
        }

        public async Task<string> GenerateCompetentPersonPdfAsync(string applicationId)
        {
            var entity = await _dbcontext.CompetentPersonRegistrations
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);
            if (entity == null) throw new Exception("Competent Person registration not found");

            var uploadPath = Path.Combine(_environment.WebRootPath, "competent-person-forms");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"cp_application_{entity.Id}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);
            var fileUrl = $"{BuildBaseUrl()}/competent-person-forms/{fileName}";

            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Application Info",
                    Rows = new List<(string, string?)>
                    {
                        ("Application Id", entity.ApplicationId),
                        ("Registration No", entity.CompetentRegistrationNo),
                        ("Registration Type", entity.RegistrationType),
                        ("Type", entity.Type),
                        ("Status", entity.Status),
                        ("Valid Upto", entity.ValidUpto?.ToString("dd/MM/yyyy"))
                    }
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "Form-CP1",
                "(See Indian Boilers Act, 1923)",
                "Application for Competent Person Registration",
                entity.ApplicationId ?? "-", entity.CreatedAt, sections);

            entity.ApplicationPDFUrl = fileUrl;
            await _dbcontext.SaveChangesAsync();
            return fileUrl;
        }

        public Task<string> GenerateCompetentPersonObjectionAsync(BoilerObjectionLetterDto dto, string applicationId)
        {
            var safeId = (dto.ApplicationId ?? applicationId).Replace("/", "_").Replace("\\", "_");
            var uploadPath = Path.Combine(_environment.WebRootPath, "boiler-objection-letters");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"cp_objection_{safeId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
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

            BoilerPdfHelper.GeneratePdf(filePath, "CP Objection Letter",
                "(See Indian Boilers Act, 1923)", "Competent Person - Objection Letter",
                dto.ApplicationId ?? "-", dto.Date, sections);

            return Task.FromResult(fileUrl);
        }

        public async Task<string> GenerateCompetentPersonCertificateAsync(string applicationId, string postName, string userName)
        {
            var entity = await _dbcontext.CompetentPersonRegistrations
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);
            if (entity == null) throw new Exception("Competent Person registration not found");

            var safeId = (entity.ApplicationId ?? applicationId).Replace("/", "_").Replace("\\", "_");
            var uploadPath = Path.Combine(_environment.WebRootPath, "certificates");
            Directory.CreateDirectory(uploadPath);
            var fileName = $"cp_certificate_{safeId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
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
                        ("Registration No", entity.CompetentRegistrationNo),
                        ("Valid Upto", entity.ValidUpto?.ToString("dd/MM/yyyy")),
                        ("Issued By", $"{userName} ({postName})"),
                        ("Issued On", DateTime.Now.ToString("dd/MM/yyyy"))
                    }
                }
            };

            BoilerPdfHelper.GeneratePdf(filePath, "CP Certificate",
                "(See Indian Boilers Act, 1923)",
                "Competent Person Registration Certificate",
                entity.ApplicationId ?? "-", DateTime.Now, sections);

            return fileUrl;
        }

        public async Task<CompetentRegistrationDetailsDto?> GetByApplicationIdAsync(string applicationId)
        {
            var reg = await _dbcontext.CompetentPersonRegistrations
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);

            if (reg == null)
                return null;

            var establishment = await _dbcontext.CompetantEstablishmentDetails
                .FirstOrDefaultAsync(x => x.RegistrationId == reg.Id);

            var occupier = await _dbcontext.CompetantOccupierDetails
                .FirstOrDefaultAsync(x => x.RegistrationId == reg.Id);

            var persons = await _dbcontext.CompetantPersonDetails
                .Where(x => x.RegistrationId == reg.Id)
                .ToListAsync();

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

            return new CompetentRegistrationDetailsDto
            {
                Id = reg.Id,
                ApplicationId = reg.ApplicationId,
                CompetentRegistrationNo = reg.CompetentRegistrationNo,

                RegistrationType = reg.RegistrationType,
                Type = reg.Type,
                Status = reg.Status,

                Version = reg.Version,
                RenewalYears = reg.RenewalYears,
                ValidUpto = reg.ValidUpto,

                Establishment = establishment == null ? null : new CompEstablishmentDto
                {
                    EstablishmentName = establishment.EstablishmentName,
                    Email = establishment.Email,
                    Mobile = establishment.Mobile,
                    Telephone = establishment.Telephone,

                    AddressLine1 = establishment.AddressLine1,
                    AddressLine2 = establishment.AddressLine2,

                    DistrictId = establishment.DistrictId,
                    TehsilId = establishment.TehsilId,
                    SdoId = establishment.SdoId,

                    Area = establishment.Area,
                    Pincode = establishment.Pincode
                },

                Occupier = occupier == null ? null : new CompOccupierDto
                {
                    Name = occupier.Name,
                    Designation = occupier.Designation,
                    Relation = occupier.Relation,

                    AddressLine1 = occupier.AddressLine1,
                    AddressLine2 = occupier.AddressLine2,

                    DistrictId = occupier.DistrictId,
                    TehsilId = occupier.TehsilId,
                    SdoId = occupier.SdoId,

                    City = occupier.City,
                    Pincode = occupier.Pincode,

                    Email = occupier.Email,
                    Mobile = occupier.Mobile,
                    Telephone = occupier.Telephone
                },

                Persons = persons.Select(p => new CompetentPersonDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    FatherName = p.FatherName,

                    DOB = p.DOB,
                    Address = p.Address,

                    Email = p.Email,
                    Mobile = p.Mobile,

                    Experience = p.Experience,
                    Qualification = p.Qualification,
                    Engineering = p.Engineering,

                    PhotoPath = p.PhotoPath,
                    SignPath = p.SignPath,
                    AttachmentPath = p.AttachmentPath
                }).ToList(),

                ApplicationHistory = applicationHistory,
                TransactionHistory = transactionHistory,

                ApplicationPDFUrl = reg.ApplicationPDFUrl,
                ObjectionLetterUrl = objectionLetter?.FileUrl,
                CertificateUrl = certificate?.CertificateUrl
            };
        }

        public async Task<CompetentRegistrationDetailsDto?> GetLatestApprovedByRegistrationNoAsync(string registrationNo)
        {
            if (string.IsNullOrWhiteSpace(registrationNo))
                throw new ArgumentException("CompetentRegistrationNo is required.");

            var latest = await _dbcontext.CompetentPersonRegistrations
                .Where(x => x.CompetentRegistrationNo == registrationNo)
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

            var establishment = await _dbcontext.CompetantEstablishmentDetails
                .FirstOrDefaultAsync(x => x.RegistrationId == latest.Id);

            var occupier = await _dbcontext.CompetantOccupierDetails
                .FirstOrDefaultAsync(x => x.RegistrationId == latest.Id);

            var persons = await _dbcontext.CompetantPersonDetails
                .Where(x => x.RegistrationId == latest.Id)
                .ToListAsync();

            return new CompetentRegistrationDetailsDto
            {
                ApplicationId = latest.ApplicationId,
                CompetentRegistrationNo = latest.CompetentRegistrationNo,

                RegistrationType = latest.RegistrationType,
                Type = latest.Type,
                Status = latest.Status,

                Version = latest.Version,
                RenewalYears = latest.RenewalYears,
                ValidUpto = latest.ValidUpto,

                Establishment = establishment == null ? null : new CompEstablishmentDto
                {
                    EstablishmentName = establishment.EstablishmentName,
                    Email = establishment.Email,
                    Mobile = establishment.Mobile,
                    Telephone = establishment.Telephone,

                    AddressLine1 = establishment.AddressLine1,
                    AddressLine2 = establishment.AddressLine2,

                    DistrictId = establishment.DistrictId,
                    TehsilId = establishment.TehsilId,
                    SdoId = establishment.SdoId,

                    Area = establishment.Area,
                    Pincode = establishment.Pincode
                },

                Occupier = occupier == null ? null : new CompOccupierDto
                {
                    Name = occupier.Name,
                    Designation = occupier.Designation,
                    Relation = occupier.Relation,

                    AddressLine1 = occupier.AddressLine1,
                    AddressLine2 = occupier.AddressLine2,

                    DistrictId = occupier.DistrictId,
                    TehsilId = occupier.TehsilId,
                    SdoId = occupier.SdoId,

                    City = occupier.City,
                    Pincode = occupier.Pincode,

                    Email = occupier.Email,
                    Mobile = occupier.Mobile,
                    Telephone = occupier.Telephone
                },

                Persons = persons.Select(p => new CompetentPersonDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    FatherName = p.FatherName,

                    DOB = p.DOB,
                    Address = p.Address,

                    Email = p.Email,
                    Mobile = p.Mobile,

                    Experience = p.Experience,

                    Qualification = p.Qualification,
                    Engineering = p.Engineering,

                    PhotoPath = p.PhotoPath,
                    SignPath = p.SignPath,
                    AttachmentPath = p.AttachmentPath
                }).ToList(),
                ApplicationHistory = applicationHistory,
                TransactionHistory = transactionHistory
            };
        }


        public async Task<List<CompetentRegistrationDetailsDto>> GetAllAsync()
        {
            var records = await _dbcontext.CompetentPersonRegistrations
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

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

            // Pre-load child tables for all records
            var allRegIds = records.Select(r => r.Id).ToList();
            var allEstablishments = await _dbcontext.CompetantEstablishmentDetails
                .Where(x => allRegIds.Contains(x.RegistrationId)).ToListAsync();
            var allOccupiers = await _dbcontext.CompetantOccupierDetails
                .Where(x => allRegIds.Contains(x.RegistrationId)).ToListAsync();
            var allPersons = await _dbcontext.CompetantPersonDetails
                .Where(x => allRegIds.Contains(x.RegistrationId)).ToListAsync();

            var result = new List<CompetentRegistrationDetailsDto>();

            foreach (var reg in records)
            {
                var establishment = allEstablishments.FirstOrDefault(x => x.RegistrationId == reg.Id);
                var occupier = allOccupiers.FirstOrDefault(x => x.RegistrationId == reg.Id);
                var persons = allPersons.Where(x => x.RegistrationId == reg.Id).ToList();

                result.Add(new CompetentRegistrationDetailsDto
                {
                    ApplicationId = reg.ApplicationId,
                    CompetentRegistrationNo = reg.CompetentRegistrationNo,

                    RegistrationType = reg.RegistrationType,
                    Type = reg.Type,
                    Status = reg.Status,

                    Version = reg.Version,
                    RenewalYears = reg.RenewalYears,
                    ValidUpto = reg.ValidUpto,

                    Establishment = establishment == null ? null : new CompEstablishmentDto
                    {
                        EstablishmentName = establishment.EstablishmentName,
                        Email = establishment.Email,
                        Mobile = establishment.Mobile,
                        Telephone = establishment.Telephone,

                        AddressLine1 = establishment.AddressLine1,
                        AddressLine2 = establishment.AddressLine2,

                        DistrictId = establishment.DistrictId,
                        TehsilId = establishment.TehsilId,
                        SdoId = establishment.SdoId,

                        Area = establishment.Area,
                        Pincode = establishment.Pincode
                    },

                    Occupier = occupier == null ? null : new CompOccupierDto
                    {
                        Name = occupier.Name,
                        Designation = occupier.Designation,
                        Relation = occupier.Relation,

                        AddressLine1 = occupier.AddressLine1,
                        AddressLine2 = occupier.AddressLine2,

                        DistrictId = occupier.DistrictId,
                        TehsilId = occupier.TehsilId,
                        SdoId = occupier.SdoId,

                        City = occupier.City,
                        Pincode = occupier.Pincode,

                        Email = occupier.Email,
                        Mobile = occupier.Mobile,
                        Telephone = occupier.Telephone
                    },

                    Persons = persons.Select(p => new CompetentPersonDto
                    {
                        Id = p.Id,
                        Name = p.Name,
                        FatherName = p.FatherName,

                        DOB = p.DOB,
                        Address = p.Address,

                        Email = p.Email,
                        Mobile = p.Mobile,

                        Experience = p.Experience,

                        Qualification = p.Qualification,
                        Engineering = p.Engineering,

                        PhotoPath = p.PhotoPath,
                        SignPath = p.SignPath,
                        AttachmentPath = p.AttachmentPath
                    }).ToList(),
                    ApplicationHistory = !string.IsNullOrEmpty(reg.ApplicationId) ? histLookup[reg.ApplicationId].ToList() : new(),
                    TransactionHistory = !string.IsNullOrEmpty(reg.ApplicationId) ? txnLookup[reg.ApplicationId].ToList() : new()
                });
            }

            return result;
        }


        //public async Task<List<CompetentPersonsDto>> GetAllPersonsAsync()
        //{
        //    return await _dbcontext.CompetantPersonDetails
        //        .Select(x => new CompetentPersonsDto
        //        {
        //            Id = x.Id,
        //            Name = x.Name
        //        })
        //        .ToListAsync();
        //}

        public async Task<CompetentPersonDto?> GetPersonByIdAsync(Guid id)
        {
            return await _dbcontext.CompetantPersonDetails
                .Select(x => new CompetentPersonDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    FatherName = x.FatherName,
                    DOB = x.DOB,
                    Address = x.Address,
                    Email = x.Email,
                    Mobile = x.Mobile,
                    Experience = x.Experience,
                    Qualification = x.Qualification,
                    Engineering = x.Engineering,
                    PhotoPath = x.PhotoPath,
                    SignPath = x.SignPath,
                    AttachmentPath = x.AttachmentPath
                })
                 .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<List<CompetentPersonsDto>> GetAllPersonsAsync(Guid userId)
        {
            return await (from p in _dbcontext.CompetantPersonDetails
                          join r in _dbcontext.CompetentPersonRegistrations
                              on p.RegistrationId equals r.Id
                          join a in _dbcontext.ApplicationRegistrations
                              on r.ApplicationId equals a.ApplicationId
                          where a.UserId == userId
                          select new CompetentPersonsDto
                          {
                              Id = p.Id,
                              Name = p.Name
                          }).ToListAsync();
        }

        //public async Task<CompetentPersonsDto?> GetPersonByIdAsync(Guid id, Guid userId)
        //{
        //    return await (from p in _dbcontext.CompetantPersonDetails
        //                  join r in _dbcontext.CompetentPersonRegistrations
        //                      on p.RegistrationId equals r.Id
        //                  join a in _dbcontext.ApplicationRegistrations
        //                      on r.ApplicationId equals a.ApplicationId
        //                  where p.Id == id && a.UserId == userId
        //                  select new CompetentPersonsDto
        //                  {
        //                      Id = p.Id,
        //                      Name = p.Name
        //                  }).FirstOrDefaultAsync();
        //}
    }
}