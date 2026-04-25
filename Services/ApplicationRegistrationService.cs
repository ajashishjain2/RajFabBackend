using iText.Commons.Actions.Contexts;
using Microsoft.EntityFrameworkCore;
using Org.BouncyCastle.Bcpg;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.Models;
using RajFabAPI.Models.BoilerModels;
using RajFabAPI.Models.CompetentPerson;
using RajFabAPI.Models.FactoryModels;
using RajFabAPI.Services.Interface;
using Serilog.Context;
using System.Reflection;
using System.Text.Json;
using static RajFabAPI.Constants.AppConstants;
using static System.Net.Mime.MediaTypeNames;

namespace RajFabAPI.Services
{
    public class ApplicationRegistrationService : IApplicationRegistrationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ApplicationRegistrationService> _logger;
        private readonly IEstablishmentRegistrationService _establishmentService;
        private readonly INonHazardousFactoryRegistrationService _nonHazardousFactoryRegistrationService;
        private readonly IApplicationWorkFlowService _applicationWorkFlowService;
        private readonly IWebHostEnvironment _environment;
        public ApplicationRegistrationService(IWebHostEnvironment environment, ApplicationDbContext db, ILogger<ApplicationRegistrationService> logger, IEstablishmentRegistrationService establishmentService, IApplicationWorkFlowService applicationWorkFlowService, INonHazardousFactoryRegistrationService nonHazardousFactoryRegistrationService)
        {
            _db = db;
            _logger = logger;
            _establishmentService = establishmentService;
            _applicationWorkFlowService = applicationWorkFlowService;
            _environment = environment;
            _nonHazardousFactoryRegistrationService = nonHazardousFactoryRegistrationService;
        }

        public async Task<List<ApplicationRegistrationDto>> GetAllAsync()
        {
            _logger.LogInformation("Retrieving all application registrations");
            var result = await _db.Set<ApplicationRegistration>()
                .Select(a => new ApplicationRegistrationDto
                {
                    Id = Guid.Parse(a.Id),
                    ModuleId = a.ModuleId,
                    ApplicationId = Guid.Parse(a.ApplicationId),
                    CreatedDate = a.CreatedDate,
                    UpdatedDate = a.UpdatedDate
                })
                .ToListAsync();
            _logger.LogInformation("Retrieved {Count} application registrations", result.Count);
            return result;
        }

        public async Task<ApplicationRegistrationDto?> GetByIdAsync(Guid id)
        {
            _logger.LogInformation("Retrieving application registration with Id {Id}", id);
            var entity = await _db.Set<ApplicationRegistration>().FirstOrDefaultAsync(a => a.Id == id.ToString());
            if (entity == null)
            {
                _logger.LogWarning("Application registration with Id {Id} not found", id);
                return null;
            }
            _logger.LogInformation("Retrieved application registration with Id {Id}", id);
            return new ApplicationRegistrationDto
            {
                Id = Guid.Parse(entity.Id),
                ModuleId = entity.ModuleId,
                ApplicationId = Guid.Parse(entity.ApplicationId),
                CreatedDate = entity.CreatedDate,
                UpdatedDate = entity.UpdatedDate
            };
        }

        public async Task<Guid> CreateAsync(CreateApplicationRegistrationDto dto)
        {
            _logger.LogInformation("Creating new application registration for ModuleId {ModuleId}, ApplicationId {ApplicationId}", dto.ModuleId, dto.ApplicationId);
            var entity = new ApplicationRegistration
            {
                Id = Guid.NewGuid().ToString(),
                ModuleId = dto.ModuleId,
                ApplicationId = dto.ApplicationId.ToString(),
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };
            _db.Set<ApplicationRegistration>().Add(entity);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Application registration created with Id {Id}", entity.Id);
            return Guid.Parse(entity.Id);
        }

        public async Task<ApplicationRegistrationDto?> UpdateAsync(Guid id, ApplicationRegistrationDto dto)
        {
            _logger.LogInformation("Updating application registration with Id {Id}", id);
            var entity = await _db.Set<ApplicationRegistration>().FirstOrDefaultAsync(a => a.Id == id.ToString());
            if (entity == null)
            {
                _logger.LogWarning("Application registration with Id {Id} not found for update", id);
                return null;
            }
            entity.ModuleId = dto.ModuleId;
            entity.ApplicationId = dto.ApplicationId.ToString();
            entity.UpdatedDate = DateTime.Now;
            await _db.SaveChangesAsync();
            _logger.LogInformation("Application registration with Id {Id} updated successfully", id);
            return new ApplicationRegistrationDto
            {
                Id = id,
                ModuleId = entity.ModuleId,
                ApplicationId = dto.ApplicationId,
                CreatedDate = entity.CreatedDate,
                UpdatedDate = entity.UpdatedDate
            };
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            _logger.LogInformation("Deleting application registration with Id {Id}", id);
            var entity = await _db.Set<ApplicationRegistration>().FirstOrDefaultAsync(a => a.Id == id.ToString());
            if (entity == null)
            {
                _logger.LogWarning("Application registration with Id {Id} not found for deletion", id);
                return false;
            }
            _db.Set<ApplicationRegistration>().Remove(entity);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Application registration with Id {Id} deleted successfully", id);
            return true;
        }

        public async Task<List<ApplicationUserDashboardDto>> GetByUserIdAsync(Guid userId)
        {
            List<ApplicationUserDashboardDto> applicationUserDashboardDtos = new List<ApplicationUserDashboardDto>();
            var appRegistrationQuery = from appReg in _db.Set<ApplicationRegistration>()
                                       join module in _db.Set<Models.FormModule>() on appReg.ModuleId equals module.Id
                                       where appReg.UserId == userId
                                       orderby appReg.CreatedDate descending
                                       select new
                                       {
                                           appReg.Id,
                                           ApplicationTypeName = module.Name,
                                           appReg.ApplicationId,
                                           appReg.CreatedDate,
                                           appReg.ModuleId,
                                           appReg.IsESignCompletedOccupier,
                                           appReg.IsESignCompletedManager,
                                       };
            var appRegistrations = await appRegistrationQuery.ToListAsync();

            foreach (var appRegistration in appRegistrations)
            {
                if (appRegistration.ApplicationTypeName == ApplicationTypeNames.NewEstablishment || appRegistration.ApplicationTypeName == ApplicationTypeNames.FactoryAmendment || appRegistration.ApplicationTypeName == ApplicationTypeNames.FactoryRenewal)
                {
                    var estDetail = from estRegistration in _db.Set<EstablishmentRegistration>()
                                    join establishmentDetail in _db.Set<EstablishmentDetail>() on estRegistration.EstablishmentDetailId equals establishmentDetail.Id
                                    where estRegistration.EstablishmentRegistrationId.ToString() == appRegistration.ApplicationId.ToString()
                                    select new
                                    {
                                        estRegistration.Status,
                                        estRegistration.CreatedDate,
                                        establishmentDetail.EstablishmentName,
                                        appRegistration.IsESignCompletedOccupier,
                                        estRegistration.IsPaymentCompleted,
                                        estRegistration.ApplicationId
                                    };
                    var estDetailSingle = await estDetail.FirstOrDefaultAsync();
                    var latestStatus = await _db.Transactions
                        .Where(x => x.ApplicationId == appRegistration.ApplicationId)
                        .OrderByDescending(x => x.Id)
                        .Select(x => x.Status)
                        .FirstOrDefaultAsync();

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = estDetailSingle.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = estDetailSingle.ApplicationId,
                        ApplicationTitle = estDetailSingle != null ? estDetailSingle.EstablishmentName : "",
                        IsPaymentCompleted = estDetailSingle.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                        IsPaymentPending = latestStatus == "PENDING"
                    });
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.MapApproval || appRegistration.ApplicationTypeName == ApplicationTypeNames.MapApprovalAmendment)
                {
                    var mapApproval = _db.FactoryMapApprovals.FirstOrDefault(x => x.Id == appRegistration.ApplicationId);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };

                    var factoryDetails = JsonSerializer.Deserialize<FactoryDetailsModel>(
                        mapApproval.FactoryDetails,
                        options
                    );

                    if (mapApproval != null)
                    {
                        applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                        {
                            ApplicationRegistrationId = appRegistration.Id,
                            ApplicationType = appRegistration.ApplicationTypeName,
                            Status = mapApproval.Status,
                            CreatedDate = appRegistration.CreatedDate,
                            ApplicationNumber = mapApproval.AcknowledgementNumber,
                            ApplicationId = appRegistration.ApplicationId,
                            ApplicationTitle = factoryDetails != null ? factoryDetails.name : "",
                            IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                        });
                    }
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.FactoryCommencementCessation)
                {
                    if (!Guid.TryParse(appRegistration.ApplicationId, out var commCessId))
                        continue;
                    var commCess = _db.CommencementCessationApplication
                            .FirstOrDefault(x => x.Id == commCessId);
                    var estReg = _db.EstablishmentRegistrations
                            .FirstOrDefault(x => x.RegistrationNumber == commCess.FactoryRegistrationNumber);
                    var estDetails = _db.EstablishmentDetails
                            .FirstOrDefault(x => x.Id == estReg.EstablishmentDetailId);
                    if (commCess != null)
                    {
                        applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                        {
                            ApplicationRegistrationId = appRegistration.Id,
                            ApplicationType = ApplicationTypeNames.FactoryCommencementCessation,
                            Status = commCess.Status,
                            CreatedDate = appRegistration.CreatedDate,
                            ApplicationNumber = commCess.ApplicationNumber,
                            ApplicationId = appRegistration.ApplicationId,
                            ApplicationTitle = estDetails != null ? estDetails.EstablishmentName : "",
                            IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                        });
                    }
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.ManagerChange)
                {
                    // Parse ApplicationId safely
                    if (!Guid.TryParse(appRegistration.ApplicationId, out var managerChangeId))
                        continue; // skip if invalid Guid

                    var managerChange = _db.ManagerChanges
                        .FirstOrDefault(x => x.Id == managerChangeId);
                    var estReg = _db.EstablishmentRegistrations
                        .FirstOrDefault(x => x.RegistrationNumber == managerChange.FactoryRegistrationNumber.ToString());
                    var estDetails = _db.EstablishmentDetails
                        .FirstOrDefault(x => x.Id == estReg.EstablishmentDetailId);

                    if (managerChange != null)
                    {
                        applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                        {
                            ApplicationRegistrationId = appRegistration.Id,
                            ApplicationType = ApplicationTypeNames.ManagerChange,
                            Status = managerChange.Status,
                            CreatedDate = appRegistration.CreatedDate,
                            ApplicationNumber = managerChange.ApplicationNumber,
                            ApplicationId = appRegistration.ApplicationId,
                            ApplicationTitle = estDetails.EstablishmentName,
                            IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                            IsESignCompletedManager = appRegistration.IsESignCompletedManager,
                        });
                    }
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.FactoryLicense ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.FactoryLicenseAmendment ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.FactoryLicenseRenewal)
                {
                    var factoryLicense = _db.FactoryLicenses
                        .FirstOrDefault(x => x.Id == appRegistration.ApplicationId);

                    if (factoryLicense == null)
                        continue;

                    // Get establishment using FactoryRegistrationNumber
                    var estReg = _db.EstablishmentRegistrations
                        .FirstOrDefault(x => x.RegistrationNumber == factoryLicense.FactoryRegistrationNumber);

                    var estDetails = estReg != null
                        ? _db.EstablishmentDetails
                            .FirstOrDefault(x => x.Id == estReg.EstablishmentDetailId)
                        : null;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName, // FactoryLicense / Amendment / Renewal
                        Status = factoryLicense.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationNumber = factoryLicense.ApplicationNumber,
                        ApplicationId = factoryLicense.Id,
                        ApplicationTitle = estDetails?.EstablishmentName ?? "Factory License",
                        IsPaymentCompleted = factoryLicense.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                        IsESignCompletedManager = appRegistration.IsESignCompletedManager,
                    });
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.AnnualReturn)
                {
                    var annualReturn = _db.AnnualReturns.FirstOrDefault(x => x.Id == appRegistration.ApplicationId);
                    var options = new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    };

                    var estReg = _db.EstablishmentRegistrations
                        .FirstOrDefault(x => x.RegistrationNumber == annualReturn.FactoryRegistrationNumber.ToString());
                    var estDetails = _db.EstablishmentDetails
                        .FirstOrDefault(x => x.Id == estReg.EstablishmentDetailId);

                    if (annualReturn != null)
                    {
                        applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                        {
                            ApplicationRegistrationId = appRegistration.Id,
                            ApplicationType = appRegistration.ApplicationTypeName,
                            Status = annualReturn.Status,
                            CreatedDate = appRegistration.CreatedDate,
                            ApplicationNumber = annualReturn.ApplicationNumber,
                            ApplicationId = appRegistration.ApplicationId,
                            ApplicationTitle = estDetails?.EstablishmentName ?? "Annual Return",
                            IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                        });
                    }
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerRegistration ||
                         appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerAmendment ||
                         appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerRenewal)
                {
                    var boilerReg = await _db.Set<BoilerRegistration>()
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);

                    if (boilerReg == null)
                        continue;

                    var latestStatus = await _db.Transactions
                        .Where(x => x.ApplicationId == appRegistration.ApplicationId)
                        .OrderByDescending(x => x.Id)
                        .Select(x => x.Status)
                        .FirstOrDefaultAsync();

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = boilerReg.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationTitle = boilerReg.BoilerRegistrationNo ?? "Boiler Registration",
                        IsPaymentCompleted = boilerReg.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                        IsPaymentPending = latestStatus == "PENDING"
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.Appeal)
                {
                    var appeal = _db.Appeals
                        .FirstOrDefault(x => x.Id == appRegistration.ApplicationId);

                    if (appeal == null)
                        continue;

                    // Get establishment using FactoryRegistrationNumber
                    var estReg = _db.EstablishmentRegistrations
                        .FirstOrDefault(x => x.RegistrationNumber == appeal.FactoryRegistrationNumber);

                    var estDetails = estReg != null
                        ? _db.EstablishmentDetails
                            .FirstOrDefault(x => x.Id == estReg.EstablishmentDetailId)
                        : null;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName, // FactoryLicense / Amendment / Renewal
                        Status = appeal.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appeal.Id,
                        ApplicationTitle = estDetails?.EstablishmentName ?? "Appeal",
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.FactoryNonHazardous)
                {
                    if (!Guid.TryParse(appRegistration.ApplicationId, out var nonHazId))
                        continue;

                    var nonHazardousFactoryData = _db.NonHazardousFactoryRegistrations
                        .FirstOrDefault(x => x.Id == nonHazId);

                    if (nonHazardousFactoryData == null)
                        continue;

                    // Get establishment using FactoryRegistrationNumber
                    var estReg = _db.EstablishmentRegistrations
                        .FirstOrDefault(x => x.RegistrationNumber == nonHazardousFactoryData.FactoryRegistrationNumber);

                    var estDetails = estReg != null
                        ? _db.EstablishmentDetails
                            .FirstOrDefault(x => x.Id == estReg.EstablishmentDetailId)
                        : null;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName, // FactoryLicense / Amendment / Renewal
                        Status = nonHazardousFactoryData.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = nonHazardousFactoryData.Id.ToString(),
                        ApplicationNumber = nonHazardousFactoryData.ApplicationNumber,
                        ApplicationTitle = estDetails?.EstablishmentName ?? "Appeal",
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerManufactureRegistration ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerManufactureAmend ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerManufactureRenewal)
                {
                    var bmReg = await _db.BoilerManufactureRegistrations
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (bmReg == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = bmReg.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = bmReg.ApplicationId,
                        ApplicationTitle = bmReg.ManufactureRegistrationNo ?? "Boiler Manufacturer",
                        IsPaymentCompleted = bmReg.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.Stplregistration ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.StplAmendment ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.Stplrenewal)
                {
                    var stpl = await _db.SteamPipeLineApplications
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (stpl == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = stpl.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = stpl.ApplicationId,
                        ApplicationTitle = stpl.SteamPipeLineRegistrationNo ?? "Steam Pipe Line",
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.EconomiserRegistration ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.Economiserrenewal)
                {
                    var eco = await _db.EconomiserRegistrations
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (eco == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = eco.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = eco.ApplicationId,
                        ApplicationTitle = eco.EconomiserRegistrationNo ?? "Economiser",
                        IsPaymentCompleted = eco.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerRepairerRegistration ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerRepairerRenewal)
                {
                    var rep = await _db.BoilerRepairerRegistrations
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (rep == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = rep.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = rep.ApplicationId,
                        ApplicationTitle = rep.RepairerRegistrationNo ?? "Boiler Repairer",
                        IsPaymentCompleted = rep.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.WelderRegistration ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.WelderRenewal)
                {
                    var welder = await _db.WelderApplications
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (welder == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = welder.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = welder.ApplicationId,
                        ApplicationTitle = welder.WelderRegistrationNo ?? "Welder",
                        IsPaymentCompleted = welder.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerDrawingRegistration ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoierDrawingRenewal)
                {
                    var drawing = await _db.BoilerDrawingApplications
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (drawing == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = drawing.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = drawing.ApplicationId,
                        ApplicationTitle = drawing.BoilerDrawingRegistrationNo ?? "Boiler Drawing",
                        IsPaymentCompleted = drawing.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerComponentFitting)
                {
                    var comp = await _db.Set<BoilerRegistration>()
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (comp == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = comp.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationTitle = comp.BoilerRegistrationNo ?? "Boiler Component/Fitting",
                        IsPaymentCompleted = comp.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerManufactureDrawing)
                {
                    var mfgDraw = await _db.BoilerDrawingApplications
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (mfgDraw == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = mfgDraw.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = mfgDraw.ApplicationId,
                        ApplicationTitle = mfgDraw.BoilerDrawingRegistrationNo ?? "Boiler Manufacture Drawing",
                        IsPaymentCompleted = mfgDraw.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.CompetentPersonRegistration)
                {
                    var cp = await _db.CompetentPersonRegistrations
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (cp == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = cp.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = cp.ApplicationId,
                        ApplicationTitle = cp.CompetentRegistrationNo ?? "Competent Person",
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.CompetentPersonEquipment)
                {
                    var cpe = await _db.CompetentEquipmentRegistrations
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (cpe == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = cpe.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = cpe.ApplicationId,
                        ApplicationTitle = cpe.CompetentEquipmentRegistrationNo ?? "Competent Person Equipment",
                        IsPaymentCompleted = cpe.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.SMTCRegistration ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerSmtc)
                {
                    var smtc = await _db.SMTCRegistrations
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (smtc == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = smtc.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = smtc.ApplicationId,
                        ApplicationTitle = smtc.SMTCRegistrationNo ?? "SMTC",
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerHazardousWorkerRegistration)
                {
                    var cert = await _db.BoilerCertificateApplications
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (cert == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = cert.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = cert.ApplicationId,
                        ApplicationTitle = cert.CertificateType ?? "Hazardous Worker",
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerAttendant ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerFoAttendant ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerFoeAttendant ||
                    appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerBoeAttendant)
                {
                    var cert = await _db.BoilerCertificateApplications
                        .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (cert == null) continue;

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = cert.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationNumber = cert.ApplicationId,
                        ApplicationTitle = cert.CertificateType ?? appRegistration.ApplicationTypeName,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                    });
                }
                else if (appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerRepair ||
                         appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerModification ||
                         appRegistration.ApplicationTypeName == ApplicationTypeNames.BoilerClosure)
                {
                    var boilerModification = await _db.Set<BoilerRepairModification>()
                       .FirstOrDefaultAsync(x => x.ApplicationId == appRegistration.ApplicationId);
                    if (boilerModification == null)
                        continue;

                    var latestStatus = await _db.Transactions
                        .Where(x => x.ApplicationId == appRegistration.ApplicationId)
                        .OrderByDescending(x => x.Id)
                        .Select(x => x.Status)
                        .FirstOrDefaultAsync();

                    applicationUserDashboardDtos.Add(new ApplicationUserDashboardDto
                    {
                        ApplicationRegistrationId = appRegistration.Id,
                        ApplicationType = appRegistration.ApplicationTypeName,
                        Status = boilerModification.Status,
                        CreatedDate = appRegistration.CreatedDate,
                        ApplicationId = appRegistration.ApplicationId,
                        ApplicationTitle = boilerModification.BoilerRegistrationNo ?? "Boiler Registration",
                        // IsPaymentCompleted = boilerModification.IsPaymentCompleted,
                        IsESignCompletedOccupier = appRegistration.IsESignCompletedOccupier,
                        IsPaymentPending = latestStatus == "PENDING"
                    });
                }
            }
            return applicationUserDashboardDtos;
        }

        public async Task<EstablishmentRegistrationDetailsDto?> GetRegistrationDetailsAsync(string registrationNumber)
        {
            var applicationData = _db.ApplicationRegistrations.AsNoTracking().FirstOrDefault(x => x.ApplicationRegistrationNumber == registrationNumber);
            _logger.LogInformation("Retrieving establishment registration details for RegistrationId {registrationNumber}", registrationNumber);
            var details = await _establishmentService.GetRegistrationDetailsAsync(applicationData.ApplicationId);
            _logger.LogInformation("Retrieved establishment registration details for RegistrationId {RegistrationId}", registrationNumber);
            return details;
        }
        public async Task<bool> UpdatePaymentStatusAsync(
            string applicationId)
        {
            using var dbTx = await _db.Database.BeginTransactionAsync();

            try
            {
                var applicationData = await (
                    from appReg in _db.Set<ApplicationRegistration>()
                    join module in _db.Set<FormModule>()
                        on appReg.ModuleId equals module.Id
                    where appReg.ApplicationId == applicationId
                    select new
                    {
                        Application = appReg,
                        ModuleName = module.Name
                    }
                ).FirstOrDefaultAsync();

                if (applicationData == null)
                    return false;

                if (applicationData.ModuleName == ApplicationTypeNames.NewEstablishment || applicationData.ModuleName == ApplicationTypeNames.FactoryAmendment || applicationData.ModuleName == ApplicationTypeNames.FactoryRenewal)
                {
                    var estReg = await _db.Set<EstablishmentRegistration>()
                        .FirstOrDefaultAsync(x =>
                            x.EstablishmentRegistrationId.ToString() ==
                            applicationId);

                    if (estReg != null)
                    {
                        estReg.IsPaymentCompleted = true;
                        estReg.UpdatedDate = DateTime.Now;
                    }

                    await _db.SaveChangesAsync();
                    await dbTx.CommitAsync();

                    return true;
                }
                else if (applicationData.ModuleName == ApplicationTypeNames.FactoryLicense || applicationData.ModuleName == ApplicationTypeNames.FactoryLicenseAmendment || applicationData.ModuleName == ApplicationTypeNames.FactoryLicenseRenewal)
                {
                    var factoryLicense = await _db.Set<FactoryLicense>()
                        .FirstOrDefaultAsync(x =>
                            x.Id.ToString() ==
                            applicationId);

                    if (factoryLicense != null)
                    {
                        factoryLicense.IsPaymentCompleted = true;
                        factoryLicense.UpdatedAt = DateTime.Now;
                    }

                    await _db.SaveChangesAsync();
                    await dbTx.CommitAsync();

                    return true;
                }
                else if (applicationData.ModuleName == ApplicationTypeNames.BoilerRegistration)
                {
                    var boilerReg = await _db.Set<BoilerRegistration>()
                        .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);

                    if (boilerReg != null)
                    {
                        boilerReg.IsPaymentCompleted = true;
                        boilerReg.UpdatedAt = DateTime.Now;
                    }

                    await _db.SaveChangesAsync();
                    await dbTx.CommitAsync();

                    return true;
                }

                return false;
            }
            catch
            {
                await dbTx.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> UpdateApplicationESignData(string prnNumber, string signedPDFBase64)
        {
            _logger.LogInformation("===== UpdateApplicationESignData STARTED =====");

            using (LogContext.PushProperty("PRN", prnNumber))
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(prnNumber))
                    {
                        _logger.LogWarning("PRN number is empty");
                        return false;
                    }

                    _logger.LogInformation("Fetching ApplicationRegistration for PRN: {PRN}", prnNumber);

                    bool isManagerSign = false;
                    var appReg = await _db.Set<ApplicationRegistration>()
                        .FirstOrDefaultAsync(r => r.ESignPrnNumberOccupier == prnNumber);

                    if (appReg == null)
                    {
                        appReg = await _db.Set<ApplicationRegistration>()
                            .FirstOrDefaultAsync(r => r.ESignPrnNumberManager == prnNumber);
                        isManagerSign = true;
                    }

                    if (appReg == null)
                    {
                        _logger.LogWarning("ApplicationRegistration not found for PRN: {PRN}", prnNumber);
                        return false;
                    }

                    if (appReg.ModuleId == Guid.Empty)
                    {
                        _logger.LogWarning("ModuleId is empty for ApplicationRegistrationId: {Id}", appReg.Id);
                        return false;
                    }

                    _logger.LogInformation("ApplicationRegistration found -> Id: {Id}, ModuleId: {ModuleId}", appReg.Id, appReg.ModuleId);

                    var module = await _db.Set<FormModule>()
                        .FirstOrDefaultAsync(m => m.Id == appReg.ModuleId);

                    if (module == null)
                    {
                        _logger.LogWarning("Module not found for ModuleId: {ModuleId}", appReg.ModuleId);
                        return false;
                    }

                    _logger.LogInformation("Module identified: {ModuleName}", module.Name);

                    byte[]? pdfBytes = null;

                    if (!string.IsNullOrWhiteSpace(signedPDFBase64))
                    {
                        _logger.LogInformation("Converting signed PDF Base64 to byte array");

                        string cleanBase64 = signedPDFBase64.Contains(",")
                            ? signedPDFBase64.Split(',')[1]
                            : signedPDFBase64;

                        pdfBytes = Convert.FromBase64String(cleanBase64);

                        _logger.LogInformation("PDF converted successfully. Byte length: {Length}", pdfBytes.Length);
                    }

                    int totalWorkers = 0;
                    Guid? factoryTypeId = null;
                    Guid? subDivisionId = null;
                    string? applicationUrl = null;
                    Guid? factoryCategoryId = null;

                    // Flag: boiler modules use BoilerCategoryMasterId in workflows (not FactoryCategoryId)
                    // and do not use the OfficeApplicationArea lookup — workflow is resolved by ModuleId only.
                    bool isBoilerModule =
                        module.Name == ApplicationTypeNames.BoilerRegistration ||
                        module.Name == ApplicationTypeNames.BoilerAmendment ||
                        module.Name == ApplicationTypeNames.BoilerRenewal ||
                        module.Name == ApplicationTypeNames.BoilerManufactureRegistration ||
                        module.Name == ApplicationTypeNames.BoilerManufactureAmend ||
                        module.Name == ApplicationTypeNames.BoilerManufactureRenewal ||
                        module.Name == ApplicationTypeNames.BoilerRepairerRegistration ||
                        module.Name == ApplicationTypeNames.BoilerRepairerRenewal ||
                        module.Name == ApplicationTypeNames.Stplregistration ||
                        module.Name == ApplicationTypeNames.StplAmendment ||
                        module.Name == ApplicationTypeNames.Stplrenewal ||
                        module.Name == ApplicationTypeNames.EconomiserRegistration ||
                        module.Name == ApplicationTypeNames.Economiserrenewal ||
                        module.Name == ApplicationTypeNames.WelderRegistration ||
                        module.Name == ApplicationTypeNames.WelderRenewal ||
                        module.Name == ApplicationTypeNames.SMTCRegistration ||
                        module.Name == ApplicationTypeNames.BoilerSmtc ||
                        module.Name == ApplicationTypeNames.BoilerDrawingRegistration ||
                        module.Name == ApplicationTypeNames.BoierDrawingRenewal ||
                        module.Name == ApplicationTypeNames.CompetentPersonRegistration ||
                        module.Name == ApplicationTypeNames.CompetentPersonEquipment ||
                        module.Name == ApplicationTypeNames.BoilerRepair ||
                        module.Name == ApplicationTypeNames.BoilerModification ||
                        module.Name == ApplicationTypeNames.BoilerClosure ||
                        module.Name == ApplicationTypeNames.BoilerInspection ||
                        module.Name == ApplicationTypeNames.BoilerBoeAttendant ||
                        module.Name == ApplicationTypeNames.BoilerFoeAttendant ||
                        module.Name == ApplicationTypeNames.BoilerAttendant ||
                        module.Name == ApplicationTypeNames.BoilerFoAttendant ||
                        module.Name == ApplicationTypeNames.BoilerComponentFitting ||
                        module.Name == ApplicationTypeNames.BoilerManufactureDrawing ||
                        module.Name == ApplicationTypeNames.BoilerHazardousWorkerRegistration;

                    using var transaction = await _db.Database.BeginTransactionAsync();

                    _logger.LogInformation("Database transaction started");

                    if (module.Name == ApplicationTypeNames.NewEstablishment ||
                        module.Name == ApplicationTypeNames.FactoryAmendment ||
                        module.Name == ApplicationTypeNames.FactoryRenewal)
                    {
                        _logger.LogInformation("Processing Establishment module workflow");

                        var estReg = await _db.Set<EstablishmentRegistration>()
                            .FirstOrDefaultAsync(x => x.EstablishmentRegistrationId == appReg.ApplicationId);

                        if (estReg == null)
                        {
                            _logger.LogWarning("EstablishmentRegistration not found for ApplicationId: {AppId}", appReg.ApplicationId);
                            return false;
                        }

                        var estDetails = await _db.Set<EstablishmentDetail>()
                            .FirstOrDefaultAsync(ed => ed.Id == estReg.EstablishmentDetailId);

                        var entityData = await _db.Set<EstablishmentEntityMapping>()
                            .FirstOrDefaultAsync(ed => ed.EstablishmentRegistrationId == estReg.EstablishmentRegistrationId);

                        if (entityData == null)
                        {
                            _logger.LogWarning("Entity mapping not found");
                            return false;
                        }

                        FactoryDetail? factorydata = null;

                        if (entityData.EntityType == "Factory")
                        {
                            factorydata = await _db.Set<FactoryDetail>()
                                .FirstOrDefaultAsync(f => f.Id == entityData.EntityId);
                        }

                        if (factorydata == null)
                        {
                            _logger.LogWarning("Factory details not found");
                            return false;
                        }

                        if (!Guid.TryParse(factorydata.SubDivisionId, out Guid parsedSubDiv))
                        {
                            _logger.LogWarning("Invalid SubDivisionId: {SubDivision}", factorydata.SubDivisionId);
                            return false;
                        }

                        totalWorkers = factorydata.NumberOfWorker ?? 0;

                        factoryTypeId = estDetails.FactoryTypeId ?? Guid.Empty;
                        subDivisionId = parsedSubDiv;

                        _logger.LogInformation(
                            "Computed Workers: {Workers}, FactoryTypeId: {FactoryTypeId}, SubDivisionId: {SubDivisionId}",
                            totalWorkers,
                            factoryTypeId,
                            subDivisionId
                        );

                        estReg.UpdatedDate = DateTime.Now;
                        applicationUrl = estReg.ApplicationPDFUrl;
                    }
                    else if (module.Name == ApplicationTypeNames.MapApproval ||
                             module.Name == ApplicationTypeNames.MapApprovalAmendment)
                    {
                        _logger.LogInformation("Processing MapApproval workflow");

                        var mapReg = await _db.Set<FactoryMapApproval>()
                            .FirstOrDefaultAsync(x => x.Id == appReg.ApplicationId);

                        if (mapReg == null)
                        {
                            _logger.LogWarning("MapApproval record not found");
                            return false;
                        }

                        var options = new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        };

                        var factoryDetails = JsonSerializer.Deserialize<FactoryDetailsModel>(
                            mapReg.FactoryDetails,
                            options
                        );

                        if (!Guid.TryParse(factoryDetails.subDivisionId, out Guid parsedSubDiv))
                        {
                            _logger.LogWarning("Invalid SubDivisionId from MapApproval");
                            return false;
                        }

                        totalWorkers =
                            (mapReg?.MaxWorkerMale ?? 0) +
                            (mapReg?.MaxWorkerFemale ?? 0) +
                            (mapReg?.MaxWorkerTransgender ?? 0);

                        Guid.TryParse(mapReg?.ProductName, out Guid parsedFactoryTypeId);
                        factoryTypeId = parsedFactoryTypeId;
                        subDivisionId = parsedSubDiv;

                        _logger.LogInformation(
                            "MapApproval Workers: {Workers}, FactoryTypeId: {FactoryTypeId}, SubDivisionId: {SubDivisionId}",
                            totalWorkers,
                            factoryTypeId,
                            subDivisionId
                        );

                        mapReg.IsESignCompleted = true;
                        mapReg.UpdatedAt = DateTime.Now;
                        applicationUrl = mapReg.ApplicationPDFUrl;
                    }
                    else if (module.Name == ApplicationTypeNames.FactoryLicense ||
                         module.Name == ApplicationTypeNames.FactoryLicenseRenewal ||
                         module.Name == ApplicationTypeNames.FactoryLicenseAmendment)
                    {
                        _logger.LogInformation("Processing FactoryLicense workflow for ApplicationId: {ApplicationId}", appReg.ApplicationId);

                        var factoryLicenseReg = await _db.Set<FactoryLicense>()
                            .FirstOrDefaultAsync(x => x.Id == appReg.ApplicationId);

                        if (factoryLicenseReg == null)
                        {
                            _logger.LogWarning("FactoryLicense record not found for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        _logger.LogInformation("Fetching EstablishmentDetailId using RegistrationNumber: {RegNo}", factoryLicenseReg.FactoryRegistrationNumber);

                        var EstablishmentDetailId = await _db.Set<EstablishmentRegistration>()
                            .Where(m => m.RegistrationNumber == factoryLicenseReg.FactoryRegistrationNumber)
                            .Select(m => m.EstablishmentDetailId)
                            .FirstOrDefaultAsync();

                        if (EstablishmentDetailId == Guid.Empty)
                        {
                            _logger.LogWarning("EstablishmentDetailId not found for RegistrationNumber: {RegNo}", factoryLicenseReg.FactoryRegistrationNumber);
                            return false;
                        }

                        var establishmentDetail = await _db.Set<EstablishmentDetail>()
                            .FirstOrDefaultAsync(m => m.Id == EstablishmentDetailId);

                        if (establishmentDetail == null)
                        {
                            _logger.LogWarning("EstablishmentDetail not found for Id: {Id}", EstablishmentDetailId);
                            return false;
                        }

                        var factoryData = await (
                                from reg in _db.Set<EstablishmentRegistration>().AsNoTracking()
                                join map in _db.Set<EstablishmentEntityMapping>().AsNoTracking()
                                    on reg.EstablishmentRegistrationId equals map.EstablishmentRegistrationId
                                join f in _db.Set<FactoryDetail>().AsNoTracking()
                                    on map.EntityId equals f.Id

                                where reg.RegistrationNumber == factoryLicenseReg.FactoryRegistrationNumber.ToString()
                                    && reg.Status == ApplicationStatus.Approved
                                    && map.EntityType == "Factory"

                                orderby reg.Version descending

                                select new
                                {
                                    f.ManufacturingType,
                                    f.NumberOfWorker,
                                    f.SubDivisionId
                                }
                            )
                            .FirstOrDefaultAsync();

                        if (factoryData == null)
                        {
                            _logger.LogWarning("Factory Data not found for Factory License ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                         if (!Guid.TryParse(factoryData.SubDivisionId, out Guid parsedSubDiv))
                        {
                            _logger.LogWarning("Invalid SubDivisionId: {SubDivision}", factoryData.SubDivisionId);
                            return false;
                        }

                        totalWorkers = factoryData.NumberOfWorker ?? 0;

                        factoryTypeId = establishmentDetail.FactoryTypeId;
                        subDivisionId = parsedSubDiv;

                        _logger.LogInformation(
                            "FactoryLicense Workers calculated: {Workers}, FactoryTypeId: {FactoryTypeId}, SubDivisionId: {SubDivisionId}",
                            totalWorkers,
                            factoryTypeId,
                            subDivisionId
                        );

                        if (isManagerSign)
                            appReg.IsESignCompletedManager = true;
                        else
                            appReg.IsESignCompletedOccupier = true;
                        appReg.UpdatedDate = DateTime.Now;
                        applicationUrl = factoryLicenseReg.ApplicationPDFUrl;

                        _logger.LogInformation("FactoryLicense ESign (isManagerSign={IsManager}) completed for ApplicationId: {ApplicationId}", isManagerSign, appReg.ApplicationId);
                    }

                    else if (module.Name == ApplicationTypeNames.ManagerChange)
                    {
                        _logger.LogInformation("Processing ManagerChange workflow for ApplicationId: {ApplicationId}", appReg.ApplicationId);

                        if (!Guid.TryParse(appReg.ApplicationId, out var mcGuid))
                        {
                            _logger.LogWarning("Invalid ManagerChange ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        var managerChangeReg = await _db.Set<ManagerChange>()
                            .FirstOrDefaultAsync(x => x.Id == mcGuid);

                        if (managerChangeReg == null)
                        {
                            _logger.LogWarning("ManagerChange record not found for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        var estDetailId = await _db.Set<EstablishmentRegistration>()
                            .Where(m => m.RegistrationNumber == managerChangeReg.FactoryRegistrationNumber.ToString())
                            .Select(m => m.EstablishmentDetailId)
                            .FirstOrDefaultAsync();

                        var establishmentDetail = await _db.Set<EstablishmentDetail>()
                            .FirstOrDefaultAsync(m => m.Id == estDetailId);

                        if (establishmentDetail == null)
                        {
                            _logger.LogWarning("EstablishmentDetail not found for ManagerChange ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        var factoryData = await (
                                from reg in _db.Set<EstablishmentRegistration>().AsNoTracking()
                                join map in _db.Set<EstablishmentEntityMapping>().AsNoTracking()
                                    on reg.EstablishmentRegistrationId equals map.EstablishmentRegistrationId
                                join f in _db.Set<FactoryDetail>().AsNoTracking()
                                    on map.EntityId equals f.Id

                                where reg.RegistrationNumber == managerChangeReg.FactoryRegistrationNumber.ToString()
                                    && reg.Status == ApplicationStatus.Approved
                                    && map.EntityType == "Factory"

                                orderby reg.Version descending

                                select new
                                {
                                    f.ManufacturingType,
                                    f.NumberOfWorker,
                                    f.SubDivisionId
                                }
                            )
                            .FirstOrDefaultAsync();

                        if (factoryData == null)
                        {
                            _logger.LogWarning("Factory Data not found for ManagerChange ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                         if (!Guid.TryParse(factoryData.SubDivisionId, out Guid parsedSubDiv))
                        {
                            _logger.LogWarning("Invalid SubDivisionId: {SubDivision}", factoryData.SubDivisionId);
                            return false;
                        }

                        totalWorkers = factoryData.NumberOfWorker ?? 0;

                        factoryTypeId = establishmentDetail.FactoryTypeId;
                        subDivisionId = parsedSubDiv;

                        if (isManagerSign)
                            appReg.IsESignCompletedManager = true;
                        else
                            appReg.IsESignCompletedOccupier = true;
                        appReg.UpdatedDate = DateTime.Now;
                        applicationUrl = managerChangeReg.ApplicationPDFUrl;

                        _logger.LogInformation("ManagerChange ESign (isManagerSign={IsManager}) completed for ApplicationId: {ApplicationId}", isManagerSign, appReg.ApplicationId);
                    }

                    else if (module.Name == ApplicationTypeNames.FactoryCommencementCessation)
                    {
                        _logger.LogInformation("Processing FactoryCommencementCessation workflow for ApplicationId: {ApplicationId}", appReg.ApplicationId);

                        var comReg = await _db.Set<CommencementCessationApplication>()
                            .FirstOrDefaultAsync(x => x.Id == Guid.Parse(appReg.ApplicationId));

                        if (comReg == null)
                        {
                            _logger.LogWarning("CommencementCessationApplication not found for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        _logger.LogInformation("Fetching EstablishmentDetailId using RegistrationNumber: {RegNo}", comReg.FactoryRegistrationNumber);

                        var EstablishmentDetailId = await _db.Set<EstablishmentRegistration>()
                            .Where(m => m.RegistrationNumber == comReg.FactoryRegistrationNumber)
                            .Select(m => m.EstablishmentDetailId)
                            .FirstOrDefaultAsync();

                        var establishmentDetail = await _db.Set<EstablishmentDetail>()
                            .FirstOrDefaultAsync(m => m.Id == EstablishmentDetailId);

                        if (establishmentDetail == null)
                        {
                            _logger.LogWarning("EstablishmentDetail not found for Id: {Id}", EstablishmentDetailId);
                            return false;
                        }

                        var factoryData = await (
                                from reg in _db.Set<EstablishmentRegistration>().AsNoTracking()
                                join map in _db.Set<EstablishmentEntityMapping>().AsNoTracking()
                                    on reg.EstablishmentRegistrationId equals map.EstablishmentRegistrationId
                                join f in _db.Set<FactoryDetail>().AsNoTracking()
                                    on map.EntityId equals f.Id

                                where reg.RegistrationNumber == comReg.FactoryRegistrationNumber.ToString()
                                    && reg.Status == ApplicationStatus.Approved
                                    && map.EntityType == "Factory"

                                orderby reg.Version descending

                                select new
                                {
                                    f.ManufacturingType,
                                    f.NumberOfWorker,
                                    f.SubDivisionId
                                }
                            )
                            .FirstOrDefaultAsync();

                        if (factoryData == null)
                        {
                            _logger.LogWarning("Factory Data not found for ManagerChange ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                         if (!Guid.TryParse(factoryData.SubDivisionId, out Guid parsedSubDiv))
                        {
                            _logger.LogWarning("Invalid SubDivisionId: {SubDivision}", factoryData.SubDivisionId);
                            return false;
                        }

                        totalWorkers = factoryData.NumberOfWorker ?? 0;

                        factoryTypeId = establishmentDetail.FactoryTypeId;
                        subDivisionId = parsedSubDiv;

                        _logger.LogInformation(
                            "CommencementCessation Workers calculated: {Workers}, FactoryTypeId: {FactoryTypeId}, SubDivisionId: {SubDivisionId}",
                            totalWorkers,
                            factoryTypeId,
                            subDivisionId
                        );

                        comReg.UpdatedDate = DateTime.Now;
                        applicationUrl = comReg.ApplicationPDFUrl;

                        _logger.LogInformation("CommencementCessation ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.FactoryNonHazardous)
                    {
                        _logger.LogInformation("Processing FactoryNonHazardous workflow for ApplicationId: {ApplicationId}", appReg.ApplicationId);

                        var nhReg = await _nonHazardousFactoryRegistrationService.GetByIdAsync(Guid.Parse(appReg.ApplicationId));

                        if (nhReg == null)
                        {
                            _logger.LogWarning("NonHazardousFactoryRegistration not found for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        totalWorkers = nhReg.ApplicationDetails.FactoryDetails.NumberOfWorker ?? 0;
                        factoryTypeId = nhReg.ApplicationDetails.FactoryDetails.FactoryTypeId;
                        subDivisionId = nhReg.ApplicationDetails.FactoryDetails.SubDivisionId;

                        _logger.LogInformation(
                            "NonHazardous Workers calculated: {Workers}, FactoryTypeId: {FactoryTypeId}, SubDivisionId: {SubDivisionId}",
                            totalWorkers,
                            factoryTypeId,
                            subDivisionId
                        );

                        nhReg.ApplicationDetails.UpdatedAt = DateTime.Now;
                        applicationUrl = nhReg.ApplicationDetails.ApplicationPDFUrl;

                        _logger.LogInformation("NonHazardous ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.AnnualReturn)
                    {
                        _logger.LogInformation("Processing AnnualReturn workflow for ApplicationId: {ApplicationId}", appReg.ApplicationId);

                        var arReg = await _db.Set<AnnualReturn>()
                            .FirstOrDefaultAsync(x => x.Id == appReg.ApplicationId);

                        if (arReg == null)
                        {
                            _logger.LogWarning("AnnualReturn record not found for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        _logger.LogInformation("Fetching EstablishmentDetailId using RegistrationNumber: {RegNo}", arReg.FactoryRegistrationNumber);

                        
                        var EstablishmentDetailId = await _db.Set<EstablishmentRegistration>()
                            .Where(m => m.RegistrationNumber == arReg.FactoryRegistrationNumber)
                            .Select(m => m.EstablishmentDetailId)
                            .FirstOrDefaultAsync();

                        var establishmentDetail = await _db.Set<EstablishmentDetail>()
                            .FirstOrDefaultAsync(m => m.Id == EstablishmentDetailId);

                        if (establishmentDetail == null)
                        {
                            _logger.LogWarning("EstablishmentDetail not found for Id: {Id}", EstablishmentDetailId);
                            return false;
                        }

                        var factoryData = await (
                                from reg in _db.Set<EstablishmentRegistration>().AsNoTracking()
                                join map in _db.Set<EstablishmentEntityMapping>().AsNoTracking()
                                    on reg.EstablishmentRegistrationId equals map.EstablishmentRegistrationId
                                join f in _db.Set<FactoryDetail>().AsNoTracking()
                                    on map.EntityId equals f.Id

                                where reg.RegistrationNumber == arReg.FactoryRegistrationNumber.ToString()
                                    && reg.Status == ApplicationStatus.Approved
                                    && map.EntityType == "Factory"

                                orderby reg.Version descending

                                select new
                                {
                                    f.ManufacturingType,
                                    f.NumberOfWorker,
                                    f.SubDivisionId
                                }
                            )
                            .FirstOrDefaultAsync();

                        if (factoryData == null)
                        {
                            _logger.LogWarning("Factory Data not found for ManagerChange ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                         if (!Guid.TryParse(factoryData.SubDivisionId, out Guid parsedSubDiv))
                        {
                            _logger.LogWarning("Invalid SubDivisionId: {SubDivision}", factoryData.SubDivisionId);
                            return false;
                        }

                        totalWorkers = factoryData.NumberOfWorker ?? 0;

                        // factoryTypeId = establishmentDetail.FactoryTypeId;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        subDivisionId = parsedSubDiv;

                        _logger.LogInformation(
                            "AnnualReturn Workers calculated: {Workers}, FactoryTypeId: {FactoryTypeId}, SubDivisionId: {SubDivisionId}",
                            totalWorkers,
                            factoryTypeId,
                            subDivisionId
                        );

                        arReg.UpdatedAt = DateTime.Now;
                        applicationUrl = arReg.ApplicationPDFUrl;

                        _logger.LogInformation("AnnualReturn ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.Appeal)
                    {
                        _logger.LogInformation("Processing Appeal workflow for ApplicationId: {ApplicationId}", appReg.ApplicationId);

                        var appealReg = await _db.Set<Appeal>()
                            .FirstOrDefaultAsync(x => x.AppealApplicationNumber == appReg.ApplicationId);

                        if (appealReg == null)
                        {
                            _logger.LogWarning("Appeal record not found for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        _logger.LogInformation("Fetching EstablishmentDetailId using RegistrationNumber: {RegNo}", appealReg.FactoryRegistrationNumber);

                        var EstablishmentDetailId = await _db.Set<EstablishmentRegistration>()
                            .Where(m => m.RegistrationNumber == appealReg.FactoryRegistrationNumber)
                            .Select(m => m.EstablishmentDetailId)
                            .FirstOrDefaultAsync();

                        var establishmentDetail = await _db.Set<EstablishmentDetail>()
                            .FirstOrDefaultAsync(m => m.Id == EstablishmentDetailId);

                        if (establishmentDetail == null)
                        {
                            _logger.LogWarning("EstablishmentDetail not found for Id: {Id}", EstablishmentDetailId);
                            return false;
                        }

                        if (!Guid.TryParse(establishmentDetail.SubDivisionId, out Guid parsedSubDiv))
                        {
                            _logger.LogWarning("Invalid SubDivisionId: {SubDivisionId}", establishmentDetail.SubDivisionId);
                            return false;
                        }

                        totalWorkers =
                           (establishmentDetail?.TotalNumberOfEmployee ?? 0) +
                           (establishmentDetail?.TotalNumberOfContractEmployee ?? 0) +
                           (establishmentDetail?.TotalNumberOfInterstateWorker ?? 0);

                        factoryTypeId = establishmentDetail.FactoryTypeId;
                        subDivisionId = parsedSubDiv;

                        _logger.LogInformation(
                            "Appeal Workers calculated: {Workers}, FactoryTypeId: {FactoryTypeId}, SubDivisionId: {SubDivisionId}",
                            totalWorkers,
                            factoryTypeId,
                            subDivisionId
                        );

                        appealReg.IsESignCompleted = true;
                        appealReg.UpdatedAt = DateTime.Now;
                        applicationUrl = appealReg.ApplicationPDFUrl;

                        _logger.LogInformation("Appeal ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.BoilerRegistration ||
                         module.Name == ApplicationTypeNames.BoilerAmendment ||
                        module.Name == ApplicationTypeNames.BoilerRenewal)
                    {
                        _logger.LogInformation("Processing BoilerRegistration workflow for ApplicationId: {ApplicationId}", appReg.ApplicationId);

                        var boilerReg = await _db.Set<BoilerRegistration>()
                            .Include(b => b.BoilerDetail)
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);

                        if (boilerReg == null)
                        {
                            _logger.LogWarning("BoilerRegistration not found for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        if (boilerReg.BoilerDetail?.SubDivisionId == null)
                        {
                            _logger.LogWarning("BoilerDetail SubDivisionId missing for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                            return false;
                        }

                        subDivisionId = boilerReg.BoilerDetail.SubDivisionId.Value;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");

                        boilerReg.IsESignCompleted = true;
                        boilerReg.UpdatedAt = DateTime.Now;
                        applicationUrl = boilerReg.ApplicationPDFUrl;

                        _logger.LogInformation("BoilerRegistration ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.BoilerManufactureRegistration ||
                             module.Name == ApplicationTypeNames.BoilerManufactureAmend ||
                             module.Name == ApplicationTypeNames.BoilerManufactureRenewal)
                    {
                        var reg = await _db.Set<BoilerManufactureRegistration>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedAt = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        subDivisionId = Guid.Parse("00000000-0000-0000-0000-000000000001"); // fallback; workflow will use factoryTypeId
                        _logger.LogInformation("BoilerManufactureRegistration ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.BoilerRepairerRegistration ||
                             module.Name == ApplicationTypeNames.BoilerRepairerRenewal)
                    {
                        var reg = await _db.Set<BoilerRepairerRegistration>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedAt = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("BoilerRepairerRegistration ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.Stplregistration ||
                             module.Name == ApplicationTypeNames.StplAmendment ||
                             module.Name == ApplicationTypeNames.Stplrenewal)
                    {
                        var reg = await _db.Set<SteamPipeLineApplication>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedAt = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("STPL ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.EconomiserRegistration ||
                             module.Name == ApplicationTypeNames.Economiserrenewal)
                    {
                        var reg = await _db.Set<EconomiserRegistration>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedDate = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("EconomiserRegistration ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.WelderRegistration ||
                             module.Name == ApplicationTypeNames.WelderRenewal)
                    {
                        var reg = await _db.Set<WelderApplication>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedDate = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("WelderApplication ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.SMTCRegistration ||
                             module.Name == ApplicationTypeNames.BoilerSmtc)
                    {
                        var reg = await _db.Set<SMTCRegistration>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedAt = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("SMTCRegistration ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.BoilerDrawingRegistration ||
                             module.Name == ApplicationTypeNames.BoierDrawingRenewal)
                    {
                        var reg = await _db.Set<BoilerDrawingApplication>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedDate = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("BoilerDrawingApplication ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.CompetentPersonRegistration)
                    {
                        var reg = await _db.Set<CompetentPersonRegistration>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedAt = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("CompetentPersonRegistration ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.CompetentPersonEquipment)
                    {
                        var reg = await _db.Set<CompetentEquipmentRegistration>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (reg == null) return false;

                        reg.IsESignCompleted = true;
                        reg.UpdatedAt = DateTime.Now;
                        applicationUrl = reg.ApplicationPDFUrl;
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("CompetentEquipmentRegistration ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.BoilerBoeAttendant ||
                             module.Name == ApplicationTypeNames.BoilerFoeAttendant ||
                             module.Name == ApplicationTypeNames.BoilerAttendant ||
                             module.Name == ApplicationTypeNames.BoilerFoAttendant ||
                             module.Name == ApplicationTypeNames.BoilerComponentFitting ||
                             module.Name == ApplicationTypeNames.BoilerManufactureDrawing ||
                             module.Name == ApplicationTypeNames.BoilerHazardousWorkerRegistration)
                    {
                        var certApp = await _db.Set<BoilerCertificateApplication>()
                            .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                        if (certApp != null)
                        {
                            certApp.IsESignCompleted = true;
                            certApp.UpdatedAt = DateTime.Now;
                            applicationUrl = certApp.ApplicationPDFUrl;
                        }
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("BoilerCertificateApplication ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else if (module.Name == ApplicationTypeNames.BoilerRepair ||
                             module.Name == ApplicationTypeNames.BoilerModification ||
                             module.Name == ApplicationTypeNames.BoilerClosure ||
                             module.Name == ApplicationTypeNames.BoilerInspection)
                    {
                        // For Closure: look up via BoilerClosures table, then resolve parent boiler
                        if (module.Name == ApplicationTypeNames.BoilerClosure)
                        {
                            var closure = await _db.Set<BoilerClosure>()
                                .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                            if (closure != null)
                            {
                                closure.IsESignCompleted = true;
                                applicationUrl = closure.ApplicationPDFUrl;
                                var parentBoiler = await _db.Set<BoilerRegistration>()
                                    .Include(b => b.BoilerDetail)
                                    .Where(x => x.BoilerRegistrationNo == closure.BoilerRegistrationNo && x.Status == "Approved")
                                    .OrderByDescending(x => x.Version)
                                    .FirstOrDefaultAsync();
                                if (parentBoiler != null)
                                {
                                    if (string.IsNullOrEmpty(applicationUrl))
                                        applicationUrl = parentBoiler.ApplicationPDFUrl;
                                    if (parentBoiler.BoilerDetail?.SubDivisionId != null)
                                        subDivisionId = parentBoiler.BoilerDetail.SubDivisionId.Value;
                                }
                            }
                        }
                        // For Repair/Modification: look up via BoilerRepairModifications, then resolve parent
                        else if (module.Name == ApplicationTypeNames.BoilerRepair || module.Name == ApplicationTypeNames.BoilerModification)
                        {
                            var repair = await _db.Set<BoilerRepairModification>()
                                .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                            if (repair != null)
                            {
                                repair.IsESignCompleted = true;
                                applicationUrl = repair.ApplicationPDFUrl;
                                var parentBoiler = await _db.Set<BoilerRegistration>()
                                    .Include(b => b.BoilerDetail)
                                    .Where(x => x.BoilerRegistrationNo == repair.BoilerRegistrationNo && x.Status == "Approved")
                                    .OrderByDescending(x => x.Version)
                                    .FirstOrDefaultAsync();
                                if (parentBoiler != null)
                                {
                                    if (string.IsNullOrEmpty(applicationUrl))
                                        applicationUrl = parentBoiler.ApplicationPDFUrl;
                                    if (parentBoiler.BoilerDetail?.SubDivisionId != null)
                                        subDivisionId = parentBoiler.BoilerDetail.SubDivisionId.Value;
                                }
                            }
                        }
                        else
                        {
                            // Inspection or other boiler sub-types stored in BoilerRegistrations
                            var boilerReg = await _db.Set<BoilerRegistration>()
                                .Include(b => b.BoilerDetail)
                                .FirstOrDefaultAsync(x => x.ApplicationId == appReg.ApplicationId);
                            if (boilerReg != null)
                            {
                                boilerReg.IsESignCompleted = true;
                                boilerReg.UpdatedAt = DateTime.Now;
                                applicationUrl = boilerReg.ApplicationPDFUrl;
                                if (boilerReg.BoilerDetail?.SubDivisionId != null)
                                    subDivisionId = boilerReg.BoilerDetail.SubDivisionId.Value;
                            }
                        }
                        totalWorkers = 60;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                        _logger.LogInformation("Boiler Repair/Modification/Closure ESign completed for ApplicationId: {ApplicationId}", appReg.ApplicationId);
                    }
                    else
                    {
                        totalWorkers = 100;
                        factoryTypeId = Guid.Parse("C3AE3BD6-E45D-4D61-A09C-25365A7EA099");
                    }

                    // Mark eSign completion on the central ApplicationRegistration record
                    if (isManagerSign)
                        appReg.IsESignCompletedManager = true;
                    else
                        appReg.IsESignCompletedOccupier = true;
                    appReg.UpdatedDate = DateTime.Now;

                    // For dual-eSign modules (FactoryLicense, ManagerChange), the workflow is only
                    // assigned after BOTH eSigns are complete (i.e., after manager eSign).
                    // On occupier eSign, just save status and return — manager eSign will trigger workflow.
                    bool isDualESignModule =
                        module.Name == ApplicationTypeNames.FactoryLicense ||
                        module.Name == ApplicationTypeNames.FactoryLicenseAmendment ||
                        module.Name == ApplicationTypeNames.FactoryLicenseRenewal ||
                        module.Name == ApplicationTypeNames.ManagerChange;

                    if (isDualESignModule && !isManagerSign)
                    {
                        _logger.LogInformation("Occupier eSign done for dual-eSign module. Saving status; workflow will be assigned after manager eSign.");
                        if (pdfBytes != null && !string.IsNullOrEmpty(applicationUrl))
                            await OverwriteExistingPdfAsync(applicationUrl, pdfBytes);
                        var historyy = new ApplicationHistory
                        {
                            ApplicationId = appReg.ApplicationId,
                            ApplicationType = module.Name,
                            Action = "E-Sign Successful",
                            PreviousStatus = null,
                            NewStatus = "",
                            Comments = "Application E-Signed By Occupier",
                            ActionBy = appReg.UserId.ToString(),
                            ActionByName = "Applicant(Occupier)",
                            ActionDate = DateTime.Now
                        };
                        _db.ApplicationHistories.Add(historyy);
                        await _db.SaveChangesAsync();
                        await transaction.CommitAsync();
                        return true;
                    }

                    ApplicationWorkFlow? workflow = null;

                    if (isBoilerModule)
                    {
                        // Boiler workflows use BoilerCategoryMasterId (not FactoryCategoryId) and are
                        // not tied to OfficeApplicationArea city lookups — find by ModuleId only.
                        workflow = await _db.Set<ApplicationWorkFlow>()
                            .Where(wf => wf.ModuleId == appReg.ModuleId && wf.IsActive)
                            .FirstOrDefaultAsync();

                        if (workflow == null)
                        {
                            _logger.LogWarning("Boiler workflow not found for ModuleId: {ModuleId}", appReg.ModuleId);
                            return false;
                        }

                        _logger.LogInformation("Boiler workflow resolved directly by ModuleId: {WorkflowId}", workflow.Id);
                    }
                    else
                    {
                        _logger.LogInformation("Determining WorkerRange for workers: {Workers}", totalWorkers);

                        var workerRange = await _db.Set<WorkerRange>()
                            .FirstOrDefaultAsync(wr =>
                                totalWorkers >= wr.MinWorkers &&
                                totalWorkers <= wr.MaxWorkers);

                        if (workerRange != null)
                        {
                            factoryCategoryId = await _db.Set<FactoryCategory>()
                                .Where(fc =>
                                    fc.WorkerRangeId == workerRange.Id &&
                                    fc.FactoryTypeId == factoryTypeId)
                                .Select(fc => (Guid?)fc.Id)
                                .FirstOrDefaultAsync();
                        }

                        _logger.LogInformation("FactoryCategoryId resolved: {FactoryCategoryId}", factoryCategoryId);

                        var officeId = await _db.Set<OfficeApplicationArea>()
                            .Where(oaa => oaa.CityId == subDivisionId)
                            .Select(oaa => (Guid?)oaa.OfficeId)
                            .FirstOrDefaultAsync();

                        if (!officeId.HasValue)
                        {
                            _logger.LogWarning("Office not found for SubDivisionId: {SubDivisionId}", subDivisionId);
                            return false;
                        }

                        _logger.LogInformation("OfficeId resolved: {OfficeId}", officeId);

                        workflow = await _db.Set<ApplicationWorkFlow>()
                            .FirstOrDefaultAsync(wf =>
                                wf.ModuleId == appReg.ModuleId &&
                                wf.FactoryCategoryId == factoryCategoryId &&
                                wf.OfficeId == officeId.Value);

                        if (workflow == null)
                        {
                            _logger.LogWarning("Workflow not found for ModuleId: {ModuleId}", appReg.ModuleId);
                            return false;
                        }
                    }

                    var workflowLevel = await _db.Set<ApplicationWorkFlowLevel>()
                        .Where(wfl => wfl.ApplicationWorkFlowId == workflow.Id)
                        .OrderBy(wfl => wfl.LevelNumber)
                        .FirstOrDefaultAsync();

                    if (workflowLevel == null)
                    {
                        _logger.LogWarning("Workflow level not found");
                        return false;
                    }

                    var roleInfo = await _db.Set<Role>()
                    .Where(r => r.Id == workflowLevel.RoleId)
                    .Select(r => new
                    {
                        Name = r.Post.Name + ", " + r.Office.City.Name
                    })
                    .FirstOrDefaultAsync();

                    _logger.LogInformation("Workflow Level determined: {LevelId}", workflowLevel.Id);

                    var approvalRequest = new ApplicationApprovalRequest
                    {
                        ModuleId = appReg.ModuleId,
                        ApplicationRegistrationId = appReg.Id,
                        ApplicationWorkFlowLevelId = workflowLevel.Id,
                        Status = "Pending",
                        CreatedDate = DateTime.Now,
                        UpdatedDate = DateTime.Now
                    };

                    var history = new ApplicationHistory
                    {
                        ApplicationId = appReg.ApplicationId,
                        ApplicationType = module.Name,
                        Action = "E-Sign Successful",
                        PreviousStatus = null,
                        NewStatus = "",
                        Comments = "Application E-Signed" + (isDualESignModule && isManagerSign ? " by Manager" : "") + " and sent to " + roleInfo.Name + " for Verification",
                        ActionBy = appReg.UserId.ToString(),
                        ActionByName = "Applicant",
                        ActionDate = DateTime.Now
                    };
                    _db.ApplicationHistories.Add(history);

                    _db.Set<ApplicationApprovalRequest>().Add(approvalRequest);

                    await _db.SaveChangesAsync();

                    _logger.LogInformation("Approval request created successfully");

                    await transaction.CommitAsync();

                    _logger.LogInformation("Transaction committed successfully");

                    if (pdfBytes != null && !string.IsNullOrEmpty(applicationUrl))
                    {
                        _logger.LogInformation("Overwriting existing PDF at: {Url}", applicationUrl);
                        await OverwriteExistingPdfAsync(applicationUrl, pdfBytes);
                    }

                    _logger.LogInformation("===== UpdateApplicationESignData COMPLETED SUCCESSFULLY =====");

                    return true;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while updating ESign data for PRN: {PRN}", prnNumber);
                    throw;
                }
            }
        }

        public async Task OverwriteExistingPdfAsync(string fileUrl, byte[] newPdfBytes)
        {
            if (string.IsNullOrWhiteSpace(fileUrl))
                throw new ArgumentException("File URL is required.", nameof(fileUrl));

            if (newPdfBytes == null || newPdfBytes.Length == 0)
                throw new ArgumentException("PDF content is empty.", nameof(newPdfBytes));

            // Convert URL → Relative Path
            string relativePath;

            if (fileUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                var uri = new Uri(fileUrl);
                relativePath = uri.AbsolutePath.TrimStart('/');
            }
            else
            {
                // In case DB already stores relative path
                relativePath = fileUrl.TrimStart('/');
            }

            // Convert Relative Path → Physical Path
            var physicalPath = Path.Combine(_environment.WebRootPath, relativePath);

            if (!File.Exists(physicalPath))
                throw new FileNotFoundException("PDF file not found on server.", physicalPath);

            // Overwrite file
            await File.WriteAllBytesAsync(physicalPath, newPdfBytes);
        }

        public async Task<bool> SavePRNNumber(string registrationId, string prnNumber)
        {
            var appReg = await _db.Set<ApplicationRegistration>()
                .FirstOrDefaultAsync(r => r.ApplicationId == registrationId);
            if (appReg == null)
                return false;

            // If occupier already completed their eSign, this is the manager's turn
            if (appReg.IsESignCompletedOccupier)
                appReg.ESignPrnNumberManager = prnNumber;
            else
                appReg.ESignPrnNumberOccupier = prnNumber;

            appReg.UpdatedDate = DateTime.Now;
            await _db.SaveChangesAsync();
            return true;
        }
    }
}