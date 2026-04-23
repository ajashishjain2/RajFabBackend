using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.Models;
using RajFabAPI.Services.Interface;
using System.Text.Json;

using iText.IO.Font.Constants;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Event;
using iText.Layout;
using iText.Layout.Borders;
using iText.Layout.Element;
using iText.Layout.Properties;

using PdfWriter = iText.Kernel.Pdf.PdfWriter;
using static RajFabAPI.Constants.AppConstants;
using System.Security.Claims;
using ImageDataFactory = iText.IO.Image.ImageDataFactory;
using PdfDoc = iText.Layout.Document;
using PdfCell = iText.Layout.Element.Cell;
using PdfTable = iText.Layout.Element.Table;
using PdfImage = iText.Layout.Element.Image;
using RajFabAPI.Models.FactoryModels;


namespace RajFabAPI.Services
{
    public class AnnualReturnService : IAnnualReturnService
    {
        private readonly ApplicationDbContext _context;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _config;

        private readonly IEstablishmentRegistrationService _estRegService;

        public AnnualReturnService(
            ApplicationDbContext context,
            IHttpContextAccessor httpContextAccessor,
            IWebHostEnvironment environment,
            IConfiguration config,
            IEstablishmentRegistrationService estRegService)
        {
            _context = context;
            _httpContextAccessor = httpContextAccessor;
            _environment = environment;
            _config = config;
            _estRegService = estRegService;

        }

        public async Task<bool> UpdateStatusAndRemark(string registrationId, string status)
        {
            try
            {
                var annualReturn = await _context.AnnualReturns
                    .FirstOrDefaultAsync(a => a.Id == registrationId);

                if (annualReturn == null)
                    return false;

                annualReturn.Status = status;
                _context.AnnualReturns.Update(annualReturn);
                await _context.SaveChangesAsync();

                return true;
            }
            catch (Exception ex)
            {
                // Log the exception (not implemented here)
                throw new Exception($"Error updating status in Annual Return Application : {ex.Message}");
            }
        }

        private async Task<string> GenerateApplicationNumberAsync()
        {
            var year = DateTime.Now.Year;
            string prefix = $"AR-";

            // Get latest application number
            var lastApp = await _context.AnnualReturns
                .Where(x => x.ApplicationNumber.StartsWith(prefix)
                        && x.ApplicationNumber.Contains($"/CIFB/{year}"))
                .OrderByDescending(x => x.CreatedAt)
                .Select(x => x.ApplicationNumber)
                .FirstOrDefaultAsync();

            int nextNumber = 1;

            if (!string.IsNullOrEmpty(lastApp))
            {
                // Format: R-482193/CIFB/2026
                int dashIndex = lastApp.IndexOf('-');
                int slashIndex = lastApp.IndexOf("/CIFB");

                if (dashIndex != -1 && slashIndex != -1)
                {
                    var numberPart = lastApp.Substring(dashIndex + 1, slashIndex - (dashIndex + 1));

                    if (int.TryParse(numberPart, out int lastNumber))
                    {
                        nextNumber = lastNumber + 1;
                    }
                }
            }

            return $"{prefix}{nextNumber:D6}/CIFB/{year}";
        }

        public async Task<ApiResponseDto<List<AnnualReturnDto>>> GetAllAnnualReturnsAsync()
        {
            try
            {
                var annualReturns = await _context.AnnualReturns
                    .OrderByDescending(a => a.CreatedAt)
                    .ToListAsync();

                var dtos = annualReturns.Select(MapToDto).ToList();

                return new ApiResponseDto<List<AnnualReturnDto>>
                {
                    Success = true,
                    Message = "Annual returns retrieved successfully",
                    Data = dtos
                };
            }
            catch (Exception ex)
            {
                return new ApiResponseDto<List<AnnualReturnDto>>
                {
                    Success = false,
                    Message = $"Error retrieving annual returns: {ex.Message}"
                };
            }
        }

        public async Task<ApiResponseDto<List<AnnualReturnDto>>> GetAnnualReturnsByFactoryRegistrationNumberAsync(string factoryRegistrationNumber)
        {
            try
            {
                if (factoryRegistrationNumber == null)
                {
                    return new ApiResponseDto<List<AnnualReturnDto>>
                    {
                        Success = false,
                        Message = $"Factory registration number is required",
                    };
                }

                var annualReturns = await _context.AnnualReturns
                    .Where(a => a.FactoryRegistrationNumber == factoryRegistrationNumber)
                    .OrderByDescending(a => a.CreatedAt)
                    .ToListAsync();

                if (!annualReturns.Any())
                {
                    return new ApiResponseDto<List<AnnualReturnDto>>
                    {
                        Success = true,
                        Message = $"No annual returns found for factory registration number: {factoryRegistrationNumber}",
                        Data = new List<AnnualReturnDto>()
                    };
                }

                var dtos = annualReturns.Select(MapToDto).ToList();

                return new ApiResponseDto<List<AnnualReturnDto>>
                {
                    Success = true,
                    Message = "Annual returns retrieved successfully",
                    Data = dtos
                };
            }
            catch (Exception ex)
            {
                return new ApiResponseDto<List<AnnualReturnDto>>
                {
                    Success = false,
                    Message = $"Error retrieving annual returns: {ex.Message}"
                };
            }
        }

        public async Task<ApiResponseDto<AnnualReturnResponseDto>> GetAnnualReturnByIdAsync(string id)
        {
            try
            {
                var annualReturn = await _context.AnnualReturns
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Id == id);

                if (annualReturn == null)
                {
                    return new ApiResponseDto<AnnualReturnResponseDto>
                    {
                        Success = false,
                        Message = $"Annual return with id {id} not found"
                    };
                }

                var dto = MapToDto(annualReturn);

                var applicationHistory = await _context.Set<ApplicationHistory>()
                    .AsNoTracking()
                    .Where(x => x.ApplicationId == annualReturn.Id)
                    .OrderByDescending(x => x.ActionDate)
                    .ToListAsync();

                var activeCertificate = await _context.Certificates
                    .AsNoTracking()
                    .Where(c => c.ApplicationId == annualReturn.Id)
                    .OrderByDescending(c => c.CertificateVersion)
                    .FirstOrDefaultAsync();

                dto.CertificatePDFUrl = activeCertificate?.CertificateUrl;

                var responseData = new AnnualReturnResponseDto
                {
                    ApplicationDetails = dto,
                    ApplicationHistory = applicationHistory
                };

                return new ApiResponseDto<AnnualReturnResponseDto>
                {
                    Success = true,
                    Message = "Annual return retrieved successfully",
                    Data = responseData
                };
            }
            catch (Exception ex)
            {
                return new ApiResponseDto<AnnualReturnResponseDto>
                {
                    Success = false,
                    Message = $"Error retrieving annual return: {ex.Message}"
                };
            }
        }

        public async Task<string> CreateAnnualReturnAsync(CreateAnnualReturnRequest request)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(request.FactoryRegistrationNumber)) throw new ArgumentException("Factory registration number is required.");

                var userIdString = _httpContextAccessor.HttpContext?
                    .User?
                    .FindFirstValue(ClaimTypes.NameIdentifier);

                if (string.IsNullOrWhiteSpace(userIdString))
                    throw new UnauthorizedAccessException("User is not authenticated");
                var userId = Guid.TryParse(userIdString, out var parsedGuid) ? parsedGuid : Guid.Empty;

                // Get the highest version for this factory registration number
                var latestRecord = await _context.AnnualReturns
                    .Where(a => a.FactoryRegistrationNumber == request.FactoryRegistrationNumber)
                    .OrderByDescending(a => a.Version)
                    .FirstOrDefaultAsync();

                decimal newVersion = 1.0m;
                if (latestRecord != null)
                {
                    // Increment the version by 0.1
                    newVersion = latestRecord.Version + 0.1m;
                }

                var annualReturn = new AnnualReturn
                {
                    Id = Guid.NewGuid().ToString(),
                    FactoryRegistrationNumber = request.FactoryRegistrationNumber,
                    IsActive = request.IsActive,
                    FormData = request.FormData.GetRawText(),
                    Version = newVersion,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now,
                    ApplicationNumber = await GenerateApplicationNumberAsync()
                };

                _context.AnnualReturns.Add(annualReturn);

                var module = await _context.Set<FormModule>()
                        .FirstOrDefaultAsync(m => m.Name == ApplicationTypeNames.AnnualReturn)
                        ?? throw new Exception("Annual Return module not found in FormModules. Please ensure the module is seeded.");

                var appReg = new ApplicationRegistration
                {
                    Id = Guid.NewGuid().ToString(),
                    ModuleId = module.Id,
                    UserId = userId,
                    ApplicationId = annualReturn.Id,
                    ApplicationRegistrationNumber = request.FactoryRegistrationNumber,
                    CreatedDate = DateTime.Now,
                    UpdatedDate = DateTime.Now
                };

                _context.ApplicationRegistrations.Add(appReg);

                var history = new ApplicationHistory
                {
                    ApplicationId = annualReturn.Id,
                    ApplicationType = module.Name,
                    Action = "Application Submitted",
                    PreviousStatus = null,
                    NewStatus = "Pending",
                    Comments = "Application Submitted and sent for payment",
                    ActionBy = userId.ToString(),
                    ActionByName = "Applicant",
                    ActionDate = DateTime.Now
                };
                _context.ApplicationHistories.Add(history);

                await _context.SaveChangesAsync();

                return annualReturn.Id;
            }
            catch (Exception ex)
            {
                throw new Exception($"Error creating Annual return application: {ex.Message}");
                // return new ApiResponseDto<AnnualReturnDto>
                // {
                //     Success = false,
                //     Message = $"Error creating annual return: {ex.Message}"
                // };
            }
        }

        public async Task<ApiResponseDto<AnnualReturnDto>> UpdateAnnualReturnAsync(string id, UpdateAnnualReturnRequest request)
        {
            try
            {
                var annualReturn = await _context.AnnualReturns
                    .FirstOrDefaultAsync(a => a.Id == id);

                if (annualReturn == null)
                {
                    return new ApiResponseDto<AnnualReturnDto>
                    {
                        Success = false,
                        Message = $"Annual return with id {id} not found"
                    };
                }

                if (request.IsActive.HasValue)
                {
                    annualReturn.IsActive = request.IsActive.Value;
                }

                if (request.FormData.HasValue)
                {
                    annualReturn.FormData = request.FormData.Value.GetRawText();
                }

                if (request.Version.HasValue)
                {
                    annualReturn.Version = request.Version.Value;
                }

                annualReturn.UpdatedAt = DateTime.Now;

                _context.AnnualReturns.Update(annualReturn);
                await _context.SaveChangesAsync();

                return new ApiResponseDto<AnnualReturnDto>
                {
                    Success = true,
                    Message = "Annual return updated successfully",
                    Data = MapToDto(annualReturn)
                };
            }
            catch (Exception ex)
            {
                return new ApiResponseDto<AnnualReturnDto>
                {
                    Success = false,
                    Message = $"Error updating annual return: {ex.Message}"
                };
            }
        }

        public async Task<ApiResponseDto<bool>> DeleteAnnualReturnAsync(string id)
        {
            try
            {
                var annualReturn = await _context.AnnualReturns
                    .FirstOrDefaultAsync(a => a.Id == id);

                if (annualReturn == null)
                {
                    return new ApiResponseDto<bool>
                    {
                        Success = false,
                        Message = $"Annual return with id {id} not found"
                    };
                }

                _context.AnnualReturns.Remove(annualReturn);
                await _context.SaveChangesAsync();

                return new ApiResponseDto<bool>
                {
                    Success = true,
                    Message = "Annual return deleted successfully",
                    Data = true
                };
            }
            catch (Exception ex)
            {
                return new ApiResponseDto<bool>
                {
                    Success = false,
                    Message = $"Error deleting annual return: {ex.Message}"
                };
            }
        }

        private AnnualReturnDto MapToDto(AnnualReturn annualReturn)
        {
            return new AnnualReturnDto
            {
                Id = annualReturn.Id,
                Status = annualReturn.Status,
                FactoryRegistrationNumber = annualReturn.FactoryRegistrationNumber,
                IsActive = annualReturn.IsActive,
                FormData = JsonDocument.Parse(annualReturn.FormData ?? "{}").RootElement,
                Version = annualReturn.Version,
                CreatedAt = annualReturn.CreatedAt,
                UpdatedAt = annualReturn.UpdatedAt,
                ApplicationNumber = annualReturn.ApplicationNumber,
                ApplicationPDFUrl = annualReturn.ApplicationPDFUrl,
                ObjectionLetterUrl = annualReturn.ObjectionLetterUrl,
            };
        }

        public async Task<string> GenerateAnnualReturnPdfAsync(string id)
        {
            var annualReturn = await _context.AnnualReturns
                .FirstOrDefaultAsync(a => a.Id == id);

            if (annualReturn == null)
                throw new Exception("Annual return not found");

            var raw = annualReturn.FormData;
            string json;

            if (raw.Trim().StartsWith("\""))
                json = JsonSerializer.Deserialize<string>(raw);
            else
                json = raw;

            var data = JsonSerializer.Deserialize<AnnualReturnFormData>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (data == null)
                throw new Exception("Invalid JSON");

            string Safe(string v) => string.IsNullOrWhiteSpace(v) ? "—" : v;

            // 📁 File setup
            var folderName = "annual-return-forms";
            var folderPath = Path.Combine(_environment.WebRootPath, folderName);
            Directory.CreateDirectory(folderPath);

            var fileName = $"annual_return_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(folderPath, fileName);

            var httpContext = _httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("HTTP context unavailable");

            var request = httpContext.Request;
            var baseUrl = _config["BaseUrl"] ?? $"{request.Scheme}://{request.Host}";
            var fileUrl = $"{baseUrl}/{folderName}/{fileName}";

            using var writer = new PdfWriter(filePath);
            using var pdf = new PdfDocument(writer);

            var bold = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
            var normal = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            // ✅ Footer + border
            pdf.AddEventHandler(PdfDocumentEvent.END_PAGE,
                new PageBorderAndFooterEventHandler(bold, normal, DateOnly.FromDateTime(DateTime.Now)));

            using var doc = new Document(pdf);
            doc.SetMargins(45, 40, 110, 40);

            // ================= HEADER =================
            doc.Add(new Paragraph("Form-25")
                .SetFont(bold).SetFontSize(13)
                .SetTextAlignment(TextAlignment.CENTER));

            doc.Add(new Paragraph("(See rule 52)")
                .SetFont(bold).SetFontSize(11)
                .SetTextAlignment(TextAlignment.CENTER));

            doc.Add(new Paragraph("UNIFIED ANNUAL RETURN FORM")
                .SetFont(bold).SetFontSize(11)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetUnderline()
                .SetMarginBottom(8));

            // ================= INSTRUCTION BOX =================
            var instrTable = new Table(1).UseAllAvailableWidth()
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 1));

            var instrCell = new Cell().SetBorder(Border.NO_BORDER).SetPadding(6);

            instrCell.Add(new Paragraph("Single Integrated Return under Labour Codes")
                .SetFont(bold).SetFontSize(9).SetTextAlignment(TextAlignment.CENTER));

            string[] instructions =
            {
        "File before end of February every year.",
        "Part-I for all establishments.",
        "Part-II only for Mines.",
        "Definitions as per OSH Code.",
        "Mandatory for contractors >50 workers."
    };

            for (int i = 0; i < instructions.Length; i++)
            {
                instrCell.Add(new Paragraph($"({i + 1}) {instructions[i]}")
                    .SetFont(normal).SetFontSize(9));
            }

            instrTable.AddCell(instrCell);
            doc.Add(instrTable);

            // ================= PART I =================
            doc.Add(new Paragraph("Applicable to All Establishments - Part-I")
                .SetFont(bold)
                .SetBackgroundColor(new DeviceRgb(230, 230, 230))
                .SetPadding(3));

            // ================= GENERAL =================
            doc.Add(new Paragraph("A. General Information").SetFont(bold));

            Table table = new Table(2).UseAllAvailableWidth();

            void Row(string k, string v)
            {
                table.AddCell(new Cell().Add(new Paragraph(k).SetFont(bold)));
                table.AddCell(new Cell().Add(new Paragraph(Safe(v)).SetFont(normal)));
            }

            Row("Factory Registration", data.factoryRegistrationNumber);
            Row("LIN", data.lin);
            Row("Establishment", data.establishmentName);
            Row("Email", data.email);
            Row("Mobile", data.mobile);
            Row("Telephone", data.telephone);
            Row("District", data.district);
            Row("State", data.state);
            Row("Pincode", data.pincode);
            Row("Premise", data.premiseName);
            Row("Sub Locality", data.subLocality);
            Row("Geo", data.geoCoordinates);
            Row("Period", $"{data.periodFrom} to {data.periodTo}");
            Row("Hours/Day", data.hoursPerDay);
            Row("Shifts", data.numberOfShifts);

            doc.Add(table);

            // ================= MANPOWER =================
            doc.Add(new Paragraph("B. Manpower").SetFont(bold));

            Table mp = new Table(4).UseAllAvailableWidth();

            void MPRow(string title, dynamic d)
            {
                mp.AddCell(title);
                mp.AddCell($"Direct: M:{d.direct.male} F:{d.direct.female} T:{d.direct.transgender} Tot:{d.direct.total}");
                mp.AddCell($"Contract: M:{d.contractor.male} F:{d.contractor.female} T:{d.contractor.transgender} Tot:{d.contractor.total}");
                mp.AddCell($"Grand: {d.grandTotal}");
            }

            MPRow("Max Employees", data.manpower.maxEmployees);
            MPRow("Avg Employees", data.manpower.avgEmployees);
            MPRow("Migrant", data.manpower.migrantWorkers);
            MPRow("Fixed Term", data.manpower.fixedTerm);

            doc.Add(mp);

            // ================= CONTRACTORS =================
            doc.Add(new Paragraph("C. Contractors").SetFont(bold));

            Table ct = new Table(3).UseAllAvailableWidth();
            ct.AddHeaderCell("Name");
            ct.AddHeaderCell("LIN");
            ct.AddHeaderCell("Labour");

            foreach (var c in data.contractors)
            {
                ct.AddCell(Safe(c.contractorName));
                ct.AddCell(Safe(c.linNo));
                ct.AddCell(Safe(c.labourCount));
            }

            doc.Add(ct);

            // ================= WELFARE =================
            doc.Add(new Paragraph("D. Welfare").SetFont(bold));
            var w = data.healthWelfare;

            doc.Add(new Paragraph($"Canteen: {w.canteen}"));
            doc.Add(new Paragraph($"Creches: {w.creches}"));
            doc.Add(new Paragraph($"Ambulance: {w.ambulanceRoom}"));
            doc.Add(new Paragraph($"Safety Committee: {w.safetyCommittee}"));
            doc.Add(new Paragraph($"Safety Officers: {w.safetyOfficers}"));
            doc.Add(new Paragraph($"Medical Practitioners: {w.medicalPractitioners}"));

            // ================= INDUSTRIAL RELATIONS =================
            doc.Add(new Paragraph("E. Industrial Relations").SetFont(bold));

            var ir = data.industrialRelations;

            doc.Add(new Paragraph($"Works Committee: {ir.worksCommittee}"));
            doc.Add(new Paragraph($"Date: {ir.worksCommitteeDate}"));
            doc.Add(new Paragraph($"Grievance: {ir.grievanceCommittee}"));
            doc.Add(new Paragraph($"Unions: {ir.numberOfUnions}"));
            doc.Add(new Paragraph($"Negotiation Union: {ir.negotiationUnion}"));
            doc.Add(new Paragraph($"Negotiation Council: {ir.negotiationCouncil}"));

            doc.Add(new Paragraph($"Discharged: {ir.discharged}, Dismissed: {ir.dismissed}, Retrenched: {ir.retrenched}, Terminated: {ir.terminated}"));

            doc.Add(new Paragraph($"Strike → Period: {ir.strike?.period}, Mandays: {ir.strike.mandaysLost}, Money Lost: {ir.strike.moneyLost}"));
            doc.Add(new Paragraph($"Lockout → Period: {ir.lockout.period}, Mandays: {ir.lockout.mandaysLost}, Money Lost: {ir.lockout.moneyLost}"));

            doc.Add(new Paragraph($"Retrenchment → Persons: {ir.retrenchmentLayoff.personsRetrenched}, Payment: {ir.retrenchmentLayoff.paymentDetails}"));

            // ================= MATERNITY =================
            doc.Add(new Paragraph("F. Maternity").SetFont(bold));
            var m = data.maternity;

            doc.Add(new Paragraph($"Female Employees: {m.femaleEmployees}"));
            doc.Add(new Paragraph($"Maternity Leave: {m.maternityLeave}"));
            doc.Add(new Paragraph($"Medical Bonus: {m.medicalBonus}"));
            doc.Add(new Paragraph($"Wage Deductions: {m.wageDeductions}"));

            // ================= BONUS =================
            doc.Add(new Paragraph("G. Bonus").SetFont(bold));
            var b = data.bonus;

            doc.Add(new Paragraph($"Employees Covered: {b.employeesCovered}"));
            doc.Add(new Paragraph($"Total Amount: {b.totalAmount}"));
            doc.Add(new Paragraph($"Paid Date: {b.paidDate}"));

            // ================= ACCIDENTS =================
            doc.Add(new Paragraph("H. Accidents").SetFont(bold));
            var a = data.accidents;

            doc.Add(new Paragraph($"Total Accidents: {a.totalAccidents}"));
            doc.Add(new Paragraph($"Fatal Names: {a.fatalAccidentsNames}"));
            doc.Add(new Paragraph($"Dangerous Occurrences: {a.dangerousOccurrences}"));
            doc.Add(new Paragraph($"Notifiable Diseases: {a.notifiableDiseases}"));

            // ================= ACCIDENT DETAILS =================
            doc.Add(new Paragraph("Accident Details").SetFont(bold));

            Table ad = new Table(3).UseAllAvailableWidth();
            ad.AddHeaderCell("Description");
            ad.AddHeaderCell("Mandays Lost");
            ad.AddHeaderCell("Production Lost");

            foreach (var d in data.accidentDetails)
            {
                ad.AddCell(Safe(d.description));
                ad.AddCell(Safe(d.mandaysLost));
                ad.AddCell(Safe(d.productionLost));
            }

            doc.Add(ad);

            // ================= CLOSE =================
            doc.Close();

            annualReturn.ApplicationPDFUrl = fileUrl;
            await _context.SaveChangesAsync();

            return filePath;
        }

        // ─────────────────────────────────────────────────────────────────────────────
        // Generate Objection Letter — Annual Return
        // ─────────────────────────────────────────────────────────────────────────────
        public async Task<string> GenerateObjectionLetter(AnnualReturnObjectionLetterDto dto, string applicationId)
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));

            var regNo = dto?.AnnualReturnData?.ApplicationDetails?.FactoryRegistrationNumber;

            if (string.IsNullOrWhiteSpace(regNo))
                throw new Exception("Invalid factory registration number");

            var EstFullData = await _estRegService
                .GetFactoryDetailsByFactoryRegistrationNumberAsync(regNo);

            if (EstFullData == null)
                throw new Exception("Factory data not found");

            var factoryData = EstFullData.Factory;

            // ─────────────────────────────────────────────────────────────
            // POWER CALCULATION
            // ─────────────────────────────────────────────────────────────
            decimal ToKW(decimal val, string unit) => unit switch
            {
                "HP" => val * 0.746m,
                "KW" => val,
                "KVA" => val * 0.8m,
                "MW" => val * 1000m,
                _ => val
            };

            decimal ConvertToHP(decimal val, string unit) => ToKW(val, unit) / 0.746m;

            var rawLoad = factoryData?.SanctionedLoad ?? 0;
            var loadUnit = (factoryData.SanctionedLoadUnit ?? "HP").ToUpper();

            var power = ConvertToHP(rawLoad, loadUnit);
            var workers = factoryData.NumberOfWorker ?? 0;

            string Type;

            if (workers < 20)
                Type = "Section 85";
            else if (workers >= 20 && power > 0)
                Type = "2 (1)(w)(i)";
            else
                Type = "2 (1)(w)(ii)";

            // ─────────────────────────────────────────────────────────────
            // FILE SETUP
            // ─────────────────────────────────────────────────────────────
            var fileName = $"objection_annual_return_{DateTime.Now:yyyyMMddHHmmss}.pdf";

            var webRootPath = _environment.WebRootPath;
            if (string.IsNullOrWhiteSpace(webRootPath))
                throw new InvalidOperationException("wwwroot not configured");

            var uploadPath = Path.Combine(webRootPath, "objection-letters");
            Directory.CreateDirectory(uploadPath);

            var filePath = Path.Combine(uploadPath, fileName);

            var httpContext = _httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("HTTP context unavailable");

            var request = httpContext.Request;
            var baseUrl = _config["BaseUrl"] ?? $"{request.Scheme}://{request.Host}";
            var fileUrl = $"{baseUrl}/objection-letters/{fileName}";

            // ─────────────────────────────────────────────────────────────
            // PDF SETUP
            // ─────────────────────────────────────────────────────────────
            var boldFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
            var regularFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            using var writer = new PdfWriter(filePath);
            using var pdf = new PdfDocument(writer);
            pdf.AddEventHandler(PdfDocumentEvent.END_PAGE, new PageBorderEventHandler());
            using var document = new Document(pdf);
            document.SetMargins(50, 50, 65, 50);

            // ═════════════════════════════════════════════════════════════
            // HEADER (MATCHED)
            // ═════════════════════════════════════════════════════════════
            document.Add(new Paragraph("Government of Rajasthan")
                .SetFont(boldFont).SetFontSize(14)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetMarginBottom(1f));

            document.Add(new Paragraph("Factories and Boilers Inspection Department")
                .SetFont(boldFont).SetFontSize(13)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetMarginBottom(1f));

            document.Add(new Paragraph("6-C, Jhalana Institutional Area, Jaipur, 302004")
                .SetFont(regularFont).SetFontSize(12)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetMarginBottom(10f));

            // ═════════════════════════════════════════════════════════════
            // APPLICATION ROW (MATCHED)
            // ═════════════════════════════════════════════════════════════
            var topRow = new Table(new float[] { 1f, 1f })
                .UseAllAvailableWidth()
                .SetBorder(Border.NO_BORDER)
                .SetMarginBottom(12f);

            topRow.AddCell(new Cell()
                .Add(new Paragraph($"Application No: {dto.AnnualReturnData.ApplicationDetails.ApplicationNumber}")
                    .SetFont(boldFont).SetFontSize(12))
                .SetBorder(Border.NO_BORDER));

            topRow.AddCell(new Cell()
                .Add(new Paragraph($"Date: {DateTime.Now:dd/MM/yyyy}")
                    .SetFont(boldFont).SetFontSize(12)
                    .SetTextAlignment(TextAlignment.RIGHT))
                .SetBorder(Border.NO_BORDER));

            document.Add(topRow);

            // ═════════════════════════════════════════════════════════════
            // NAME + ADDRESS (MATCHED)
            // ═════════════════════════════════════════════════════════════
            document.Add(new Paragraph(EstFullData.EstablishmentDetail.Name ?? "-")
                .SetFont(regularFont).SetFontSize(12)
                .SetMarginBottom(1f));

            var address =
                $"{factoryData.AddressLine1}, {factoryData.AddressLine2}\n" +
                $"{factoryData.Area}, {factoryData.SubDivisionName}\n" +
                $"{factoryData.DistrictName} - {factoryData.Pincode}";

            var addressLines = address.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < addressLines.Length; i++)
            {
                document.Add(new Paragraph(addressLines[i].Trim())
                    .SetFont(regularFont).SetFontSize(12)
                    .SetMarginBottom(i == addressLines.Length - 1 ? 10f : 1f));
            }

            // ═════════════════════════════════════════════════════════════
            // SUBJECT (MATCHED)
            // ═════════════════════════════════════════════════════════════
            var subPara = new Paragraph();
            subPara.Add(new Text("Sub:- ").SetFont(boldFont).SetFontSize(12));
            subPara.Add(new Text("Objections in  Annual Return").SetFont(regularFont).SetFontSize(12));

            document.Add(subPara.SetMarginBottom(4f));

            // ═════════════════════════════════════════════════════════════
            // INTRO LINE (MATCHED)
            // ═════════════════════════════════════════════════════════════
            document.Add(new Paragraph(
                    "The details of your factory as per application are shown below:-")
                .SetFont(regularFont).SetFontSize(12)
                .SetMarginBottom(4f));

            // ═════════════════════════════════════════════════════════════
            // RED BORDER TABLE (MATCHED)
            // ═════════════════════════════════════════════════════════════
            var table = new Table(new float[] { 150f, 1f })
                .UseAllAvailableWidth()
                .SetMarginBottom(12f);

            PdfCell RedCell(string text, PdfFont font)
            {
                var border = new SolidBorder(new DeviceRgb(220, 0, 0), 1.5f);

                return new Cell()
                    .Add(new Paragraph(text ?? "-").SetFont(font).SetFontSize(12))
                    .SetBorderTop(border)
                    .SetBorderBottom(border)
                    .SetBorderLeft(border)
                    .SetBorderRight(border)
                    .SetPadding(5f);
            }

            table.AddCell(RedCell("Manufacturing Process", boldFont));
            table.AddCell(RedCell(factoryData.ManufacturingType ?? "-", regularFont));

            table.AddCell(RedCell("Type", boldFont));
            table.AddCell(RedCell(Type, regularFont));

            table.AddCell(RedCell("Category", boldFont));
            table.AddCell(RedCell("-", regularFont));

            table.AddCell(RedCell("Workers", boldFont));
            table.AddCell(RedCell(workers.ToString(), regularFont));

            document.Add(table);

            // ═════════════════════════════════════════════════════════════
            // OBJECTIONS (MATCHED STYLE — NOT NUMBERED)
            // ═════════════════════════════════════════════════════════════
            document.Add(new Paragraph("Following objections are need to be removed related to your factory - ")
                .SetFont(regularFont).SetFontSize(12)
                .SetMarginBottom(12f));

            var objections = JsonSerializer.Deserialize<Dictionary<string, DocumentStateDto>>(
                dto.Objections,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            var remarksList = objections?
                .Where(x => x.Value.Checked)
                .Select(x => $"{x.Key}: {x.Value.Remark}")
                .ToList() ?? new List<string>();

            string finalRemarks = string.Join("\n", remarksList);

            document.Add(new Paragraph(finalRemarks)
                .SetFont(regularFont)
                .SetFontSize(12)
                .SetMarginBottom(6f));

            document.Add(new Paragraph("").SetMarginBottom(10f));

            // ═════════════════════════════════════════════════════════════
            // CLOSING LINE (MATCHED)
            // ═════════════════════════════════════════════════════════════
            document.Add(new Paragraph(
                    "Please comply with the above observations and submit relevant details/documents")
                .SetFont(regularFont).SetFontSize(12)
                .SetMarginBottom(30f));

            // ═════════════════════════════════════════════════════════════
            // SIGNATURE (MATCHED)
            // ═════════════════════════════════════════════════════════════
            var imageData = ImageDataFactory.Create("wwwroot/chief_signature.jpg");

            var sigOuterTable = new Table(new float[] { 1f, 1f })
                .UseAllAvailableWidth()
                .SetBorder(Border.NO_BORDER)
                .SetMarginBottom(8f);

            sigOuterTable.AddCell(new Cell().SetBorder(Border.NO_BORDER));

            var sigCell = new Cell()
                .SetBorder(Border.NO_BORDER)
                .SetTextAlignment(TextAlignment.RIGHT);

            var innerDiv = new Div()
                .SetWidth(250)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetHorizontalAlignment(HorizontalAlignment.RIGHT);

            innerDiv.Add(new Image(imageData).ScaleToFit(150, 50));
            innerDiv.Add(new Paragraph($"( {dto.SignatoryName} )").SetFont(regularFont));
            innerDiv.Add(new Paragraph(dto.SignatoryDesignation).SetFont(regularFont));
            innerDiv.Add(new Paragraph(dto.SignatoryLocation).SetFont(regularFont));

            sigCell.Add(innerDiv);
            sigOuterTable.AddCell(sigCell);

            document.Add(sigOuterTable);

            // ═════════════════════════════════════════════════════════════
            // FOOTER (MATCHED)
            // ═════════════════════════════════════════════════════════════
            var pageWidth = pdf.GetDefaultPageSize().GetWidth();

            document.Add(new Paragraph(
                    "This is a computer generated certificate and bears scanned signature. No physical signature is required on this document. You " +
                    "can verify this document by visiting www.rajfab.rajasthan.gov.in and entering Application No./ID after clicking the link for " +
                    "verification on the page.")
                .SetFont(regularFont).SetFontSize(7)
                .SetFontColor(ColorConstants.GRAY)
                .SetTextAlignment(TextAlignment.JUSTIFIED)
                .SetFixedPosition(35, 33, pageWidth - 70));

            document.Close();

            // SAVE URL
            var annualReturnApp = await _context.AnnualReturns
                .FirstOrDefaultAsync(x => x.Id == applicationId);
            if (annualReturnApp != null)
            {
                annualReturnApp.ObjectionLetterUrl = fileUrl;
                await _context.SaveChangesAsync();
            }

            return fileUrl;
        }

        public async Task<string> GenerateCertificateAsync(AnnualReturnCertificateRequestDto dto, Guid userId, string applicationId)
        {
            var application = await _context.AnnualReturns
                .FirstOrDefaultAsync(f => f.Id == applicationId);

            if (application == null)
                throw new KeyNotFoundException("Application not found.");

            // Get user details (Approval Authority - the signer)
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null)
                throw new KeyNotFoundException("User not found");

            var officePost = await (
                from ur in _context.UserRoles
                join r in _context.Roles on ur.RoleId equals r.Id
                join p in _context.Posts on r.PostId equals p.Id
                join o in _context.Offices on r.OfficeId equals o.Id
                join c in _context.Cities on o.CityId equals c.Id
                where ur.UserId == userId
                select new
                {
                    OfficeName = o.Name,
                    PostName = p.Name,
                    CityName = c.Name,
                    PostId = p.Id
                }
            ).FirstOrDefaultAsync();

            if (officePost == null)
            {
                throw new Exception("No office post found for this user");
            }

            var certificateUrl = await GenerateAnnualReturnCertificatePdf(application, dto, officePost.PostName + ", " + officePost.CityName, user.FullName);

            var module = await _context.Set<FormModule>().FirstOrDefaultAsync(m => m.Name == ApplicationTypeNames.MapApproval);
            if (module == null)
                throw new InvalidOperationException("MapApproval module not found.");

            var certificate = new Certificate
            {
                RegistrationNumber = application.ApplicationNumber,
                CertificateVersion = 1.0m,
                StartDate = DateTime.TryParse(dto.StartDate, out var start) ? start : DateTime.Now,
                // EndDate = DateTime.TryParse(dto.EndDate, out var end) ? end : DateTime.Now.AddYears(1),
                CertificateUrl = certificateUrl,
                IssuedByUserId = userId,
                IssuedAt = DateTime.Now,
                Status = "PendingESign",
                ModuleId = module.Id,
                Remarks = dto.Remarks,
                ApplicationId = applicationId,
                IsESignCompleted = false
            };
            _context.Set<Certificate>().Add(certificate);

            var history = new Models.ApplicationHistory
            {
                ApplicationId = applicationId,
                ApplicationType = "FactoryMapApproval",
                Action = "Certificate Generated",
                PreviousStatus = application.Status,
                NewStatus = application.Status,
                Comments = "Certificate generated and sent for e-sign",
                ActionBy = userId.ToString(),
                ActionDate = DateTime.Now
            };
            _context.ApplicationHistories.Add(history);

            await _context.SaveChangesAsync();

            return certificate.Id.ToString();
        }

        private async Task<string> GenerateAnnualReturnCertificatePdf(
            AnnualReturn application,
            AnnualReturnCertificateRequestDto dto,
            string postName,
            string userName)
        {
            var fileName = $"annual_return_certificate_{DateTime.Now:yyyyMMddHHmmss}.pdf";

            var EstFullData = await _estRegService
                .GetFactoryDetailsByFactoryRegistrationNumberAsync(application.FactoryRegistrationNumber);

            var webRootPath = _environment.WebRootPath;
            if (string.IsNullOrWhiteSpace(webRootPath))
                throw new InvalidOperationException("wwwroot is not configured.");

            var uploadPath = Path.Combine(webRootPath, "certificates");
            Directory.CreateDirectory(uploadPath);
            var filePath = Path.Combine(uploadPath, fileName);

            var httpContext = _httpContextAccessor.HttpContext
                ?? throw new InvalidOperationException("HTTP context unavailable");
            var request = httpContext.Request;
            var baseUrl = _config["BaseUrl"] ?? $"{request.Scheme}://{request.Host}";
            var fileUrl = $"{baseUrl}/certificates/{fileName}";

            var boldFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
            var regularFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            var factory = EstFullData.Factory;

            int totalWorkers = factory.NumberOfWorker ?? 0;
            string factoryTypeName = EstFullData.EstablishmentDetail.FactoryTypeName ?? "-";

            DateOnly footerDate = DateOnly.FromDateTime(DateTime.Today);

            using (var writer = new PdfWriter(filePath))
            using (var pdf = new PdfDocument(writer))
            using (var document = new Document(pdf))
            {
                pdf.AddEventHandler(PdfDocumentEvent.END_PAGE,
                    new PageBorderAndFooterEventHandler(
                        boldFont, regularFont,
                        footerDate, "wwwroot/chief_signature.jpg", postName, userName));

                document.SetMargins(40, 40, 130, 40);

                // ─── HEADER ─────────────────────────────────────────────
                var headerTable = new Table(new float[] { 90f, 320f, 90f })
                    .UseAllAvailableWidth()
                    .SetBorder(Border.NO_BORDER)
                    .SetMarginBottom(6f);

                headerTable.AddCell(new Cell().SetBorder(Border.NO_BORDER));

                var centerCell = new Cell()
                    .SetBorder(Border.NO_BORDER)
                    .SetTextAlignment(TextAlignment.CENTER);
                centerCell.Add(new Paragraph("Government of Rajasthan")
                    .SetFont(boldFont).SetFontSize(12).SetTextAlignment(TextAlignment.CENTER).SetMarginBottom(1f));
                centerCell.Add(new Paragraph("Factories and Boilers Inspection Department")
                    .SetFont(boldFont).SetFontSize(11).SetTextAlignment(TextAlignment.CENTER).SetMarginBottom(1f));
                centerCell.Add(new Paragraph("6-C, Jhalana Institutional Area, Jaipur, 302004")
                    .SetFont(regularFont).SetFontSize(9).SetTextAlignment(TextAlignment.CENTER).SetMarginBottom(4f));
                headerTable.AddCell(centerCell);

                headerTable.AddCell(new Cell().SetBorder(Border.NO_BORDER));
                document.Add(headerTable);

                // ─── Application Id + Date ────────────────────────────────────────────
                var topRow = new Table(new float[] { 1f, 1f })
                    .UseAllAvailableWidth()
                    .SetBorder(Border.NO_BORDER)
                    .SetMarginBottom(2f);
                topRow.AddCell(new Cell()
                    .Add(new Paragraph($"Application No.: {application.ApplicationNumber}")
                        .SetFont(boldFont).SetFontSize(10))
                    .SetBorder(Border.NO_BORDER));
                topRow.AddCell(new Cell()
                    .Add(new Paragraph($"Date: {DateTime.Now:dd/MM/yyyy}")
                        .SetFont(boldFont).SetFontSize(10)
                        .SetTextAlignment(TextAlignment.RIGHT))
                    .SetBorder(Border.NO_BORDER));

                document.Add(topRow);

                // ─── FACTORY DETAILS ───────────────────────────────────
                document.Add(new Paragraph(EstFullData.EstablishmentDetail.Name ?? "-")
                    .SetFont(boldFont).SetFontSize(11));

                var address = string.Join("\n", new[]
                {
                    $"{factory.AddressLine1}, {factory.AddressLine2}",
                    $"{factory.Area}, {factory.TehsilName}, {factory.SubDivisionName}",
                    $"{factory.DistrictName} - {factory.Pincode}"
                });

                document.Add(new Paragraph(address)
                    .SetFont(regularFont).SetFontSize(11).SetMarginBottom(8f));

                // ─── SUBJECT (FIXED) ───────────────────────────────────
                document.Add(new Paragraph("Sub:- Approval of Annual Return")
                    .SetFont(boldFont).SetFontSize(11).SetMarginBottom(3f));

                document.Add(new Paragraph(
                        "The details of your factory as per application and documents are shown below:-")
                    .SetFont(regularFont).SetFontSize(11).SetMarginBottom(6f));

                // ─── DETAILS TABLE ────────────────────────────────────
                var table = new Table(new float[] { 150f, 350f })
                    .UseAllAvailableWidth()
                    .SetMarginBottom(10f);

                void AddRow(string key, string value)
                {
                    table.AddCell(new Cell().Add(new Paragraph(key).SetFont(boldFont)));
                    table.AddCell(new Cell().Add(new Paragraph(value ?? "-")));
                }

                AddRow("Manufacturing Process", factory.ManufacturingDetail);
                AddRow("Category", factoryTypeName);
                AddRow("Workers", totalWorkers.ToString());
                document.Add(table);

                // ─── DECLARATION ──────────────────────────────────────
                document.Add(new Paragraph(
                        "This certificate is issued based on the information furnished in the Annual Return. " +
                        "In case any discrepancy is found, appropriate action may be taken as per applicable laws.")
                    .SetFont(regularFont).SetFontSize(11).SetMarginBottom(20f));

                // ─── FOOTER DISCLAIMER ───────────────────────────────
                var pageWidth = pdf.GetDefaultPageSize().GetWidth();

                document.Add(new Paragraph(
                        "This is a computer generated certificate and bears scanned signature. No physical signature is required. " +
                        "You can verify this document by visiting rajfab.rajasthan.gov.in.")
                    .SetFont(regularFont).SetFontSize(7)
                    .SetFontColor(ColorConstants.GRAY)
                    .SetTextAlignment(TextAlignment.JUSTIFIED)
                    .SetFixedPosition(35, 10, pageWidth - 70));
            }

            return fileUrl;
        }


        // ─────────────────────────────────────────────────────────────────────────────
        // Certificate: vertical side-text on every page (right edge, rotated 90° CCW)
        // ─────────────────────────────────────────────────────────────────────────────
        private sealed class AnnualReturnCertSideTextEventHandler : AbstractPdfDocumentEventHandler
        {
            private readonly PdfFont _font;
            private readonly string _text;

            public AnnualReturnCertSideTextEventHandler(PdfFont font, string text)
            {
                _font = font;
                _text = text;
            }

            protected override void OnAcceptedEvent(AbstractPdfDocumentEvent @event)
            {
                if (@event is not PdfDocumentEvent docEvent) return;
                var page = docEvent.GetPage();
                var rect = page.GetPageSize();
                var canvas = new PdfCanvas(page);
                canvas.SaveState();
                canvas.BeginText();
                canvas.SetFontAndSize(_font, 9);
                float tx = rect.GetWidth() - 18f;
                float ty = (rect.GetHeight() / 2f) - 80f;
                canvas.SetTextMatrix(0, 1, -1, 0, tx, ty);
                canvas.ShowText(_text);
                canvas.EndText();
                canvas.RestoreState();
                canvas.Release();
            }
        }

        // ─────────────────────────────────────────────────────────────────────────────
        // Draws a border rectangle on every page
        // ─────────────────────────────────────────────────────────────────────────────
        private sealed class PageBorderEventHandler : AbstractPdfDocumentEventHandler
        {
            protected override void OnAcceptedEvent(AbstractPdfDocumentEvent @event)
            {
                if (@event is not PdfDocumentEvent docEvent) return;
                var page = docEvent.GetPage();
                var rect = page.GetPageSize();
                var canvas = new PdfCanvas(page);
                canvas
                    .SetStrokeColor(ColorConstants.BLACK)
                    .SetLineWidth(1.5f)
                    .Rectangle(25, 25, rect.GetWidth() - 50, rect.GetHeight() - 50)
                    .Stroke();
                canvas.Release();
            }
        }

        private sealed class PageBorderAndFooterEventHandler : AbstractPdfDocumentEventHandler
        {
            private readonly PdfFont _boldFont;
            private readonly PdfFont _regularFont;
            private readonly DateOnly _date;
            private readonly string _postName;
            private readonly string _userName;
            private readonly string? _signatureUrl;

            public PageBorderAndFooterEventHandler(PdfFont boldFont, PdfFont regularFont, DateOnly date, string? signatureUrl = null, string postName = "", string userName = "")
            {
                _boldFont = boldFont;
                _regularFont = regularFont;
                _date = date;
                _postName = postName;
                _userName = userName;
                _signatureUrl = signatureUrl;
            }

            protected override void OnAcceptedEvent(AbstractPdfDocumentEvent @event)
            {
                if (@event is not PdfDocumentEvent docEvent) return;
                var pdfDoc = docEvent.GetDocument();
                var page = docEvent.GetPage();
                var rect = page.GetPageSize();

                // ONE PdfCanvas per page — reused for all drawing operations.
                // Creating multiple PdfCanvas(page) instances for the same page appends
                // independent content streams; when all are released at document close
                // iText7 tries to finalise the pages tree multiple times → error.
                var pdfCanvas = new PdfCanvas(page);

                float pageWidth = rect.GetWidth();
                float pageHeight = rect.GetHeight();

                // ───── Page Border
                pdfCanvas
                    .SetStrokeColor(ColorConstants.BLACK)
                    .SetLineWidth(1.5f)
                    .Rectangle(25, 25, pageWidth - 50, pageHeight - 50)
                    .Stroke();

                // ───── Separator Line (above footer zone)
                float lineY = 70f;
                pdfCanvas
                    .SetStrokeColor(new DeviceRgb(180, 180, 180))
                    .SetLineWidth(0.5f)
                    .MoveTo(30, lineY)
                    .LineTo(pageWidth - 30, lineY)
                    .Stroke();

                float zoneHeight = 65f;
                float zoneY = lineY + 4f;
                float signColWidth = 180f;
                float stampBoxWidth = 220f;
                float belowY = lineY - 4f - zoneHeight;
                float signBoxX = pageWidth - 30f - signColWidth;
                int pageNumber = pdfDoc.GetPageNumber(page);

                // ── All Canvas wrappers share the same PdfCanvas ──────────────────────

                // Right: Signature image
                if (!string.IsNullOrWhiteSpace(_signatureUrl))
                {
                    float sigX = pageWidth - 30f - signColWidth;
                    using (var sigCanvas = new Canvas(pdfCanvas,
                        new iText.Kernel.Geom.Rectangle(sigX, zoneY, signColWidth, zoneHeight)))
                    {
                        sigCanvas.Add(new PdfImage(ImageDataFactory.Create(_signatureUrl))
                            .ScaleToFit(signColWidth, zoneHeight - 10f)
                            .SetHorizontalAlignment(HorizontalAlignment.CENTER));
                    }
                }

                // Below separator — Left: Dated
                using (var leftCanvas = new Canvas(pdfCanvas,
                    new iText.Kernel.Geom.Rectangle(30f, belowY, stampBoxWidth / 2f, zoneHeight)))
                {
                    leftCanvas.Add(new Paragraph($"Dated: {_date}")
                        .SetFont(_regularFont).SetFontSize(7.5f).SetMargin(0f).SetPaddingTop(6f));
                }

                // Below separator — Center: Page N
                using (var centerCanvas = new Canvas(pdfCanvas,
                    new iText.Kernel.Geom.Rectangle(0f, belowY, pageWidth, zoneHeight)))
                {
                    centerCanvas.Add(new Paragraph($"Page {pageNumber}")
                        .SetFont(_regularFont).SetFontSize(7.5f)
                        .SetTextAlignment(TextAlignment.CENTER)
                        .SetMargin(0f).SetPaddingTop(6f));
                }

                // Below separator — Right: signature label
                using (var signLabelCanvas = new Canvas(pdfCanvas,
                    new iText.Kernel.Geom.Rectangle(signBoxX, belowY, signColWidth, zoneHeight)))
                {
                    if (!string.IsNullOrWhiteSpace(_userName))
                    {
                        // Name (top)
                        signLabelCanvas.Add(new Paragraph($"({_userName ?? "-"})")
                            .SetFont(_boldFont)
                            .SetFontSize(7f)
                            .SetTextAlignment(TextAlignment.CENTER)
                            .SetMargin(0f)
                            .SetPaddingTop(2f));
                    }
                    if (!string.IsNullOrWhiteSpace(_postName))
                    {
                        // Post name (middle)
                        signLabelCanvas.Add(new Paragraph(_postName ?? "-")
                            .SetFont(_regularFont)
                            .SetFontSize(6.5f)
                            .SetTextAlignment(TextAlignment.CENTER)
                            .SetMargin(0f)
                            .SetPaddingTop(1f));
                    }
                    // Signature label (bottom)
                    signLabelCanvas.Add(new Paragraph("Signature / E-sign / Digital sign")
                        .SetFont(_regularFont)
                        .SetFontSize(6.5f)
                        .SetTextAlignment(TextAlignment.CENTER)
                        .SetMargin(0f)
                        .SetPaddingTop(4f));
                }

                // Release the single PdfCanvas only after all drawing is complete
                pdfCanvas.Release();
            }
        }

        // ─────────────────────────────────────────────────────────────────────────────
        // Certificate: vertical side-text on every page
        // ─────────────────────────────────────────────────────────────────────────────
        private sealed class CertSideTextEventHandler : AbstractPdfDocumentEventHandler
        {
            private readonly PdfFont _font;
            private readonly string _text;

            public CertSideTextEventHandler(PdfFont font, string text)
            {
                _font = font;
                _text = text;
            }

            protected override void OnAcceptedEvent(AbstractPdfDocumentEvent @event)
            {
                if (@event is not PdfDocumentEvent docEvent) return;
                var page = docEvent.GetPage();
                var rect = page.GetPageSize();
                var canvas = new PdfCanvas(page);

                // Vertical text: rotated 90° CCW, positioned on the right edge
                canvas.SaveState();
                canvas.BeginText();
                canvas.SetFontAndSize(_font, 15);
                // 90° CCW rotation matrix: [cos90, sin90, -sin90, cos90, tx, ty] = [0, 1, -1, 0, tx, ty]
                float tx = rect.GetWidth() - 10f;
                float ty = (rect.GetHeight() / 2f) - 80f; // vertically centered
                canvas.SetTextMatrix(0, 1, -1, 0, tx, ty);
                canvas.ShowText(_text);
                canvas.EndText();
                canvas.RestoreState();
                canvas.Release();
            }
        }

        // ─────────────────────────────────────────────────────────────────────────────
        // Per-page border + footer handler for Plan Approval PDF
        // ─────────────────────────────────────────────────────────────────────────────
        private sealed class AnnualReturnPageBorderAndFooterEventHandler : AbstractPdfDocumentEventHandler
        {
            private readonly PdfFont _boldFont;
            private readonly PdfFont _regularFont;
            private readonly string _date;

            public AnnualReturnPageBorderAndFooterEventHandler(PdfFont boldFont, PdfFont regularFont, string date)
            {
                _boldFont = boldFont;
                _regularFont = regularFont;
                _date = date;
            }

            protected override void OnAcceptedEvent(AbstractPdfDocumentEvent @event)
            {
                if (@event is not PdfDocumentEvent docEvent) return;
                var pdfDoc = docEvent.GetDocument();
                var page = docEvent.GetPage();
                var rect = page.GetPageSize();
                var canvas = new PdfCanvas(page);

                // Border
                canvas
                    .SetStrokeColor(ColorConstants.BLACK)
                    .SetLineWidth(1.5f)
                    .Rectangle(25, 25, rect.GetWidth() - 50, rect.GetHeight() - 50)
                    .Stroke();

                // Separator line above footer
                float lineY = 65f;
                canvas
                    .SetStrokeColor(new DeviceRgb(180, 180, 180))
                    .SetLineWidth(0.5f)
                    .MoveTo(30, lineY)
                    .LineTo(rect.GetWidth() - 30, lineY)
                    .Stroke();

                float footerY = 38f;
                float pageWidth = rect.GetWidth();
                int pageNumber = pdfDoc.GetPageNumber(page);

                // Left: Dated
                using (var leftCanvas = new Canvas(canvas,
                    new iText.Kernel.Geom.Rectangle(30, footerY, 250, 22)))
                {
                    leftCanvas.Add(new Paragraph($"Dated: {_date}")
                        .SetFont(_regularFont).SetFontSize(9).SetMargin(0));
                }

                // Center: Page number
                using (var centerCanvas = new Canvas(canvas,
                    new iText.Kernel.Geom.Rectangle(0, footerY, pageWidth, 22)))
                {
                    centerCanvas.Add(new Paragraph($"Page {pageNumber}")
                        .SetFont(_regularFont).SetFontSize(9)
                        .SetTextAlignment(TextAlignment.CENTER).SetMargin(0));
                }

                // Right: Signature line
                using (var rightCanvas = new Canvas(canvas,
                    new iText.Kernel.Geom.Rectangle(pageWidth - 280, footerY, 250, 22)))
                {
                    rightCanvas.Add(new Paragraph("e-sign / Signature of occupier")
                        .SetFont(_regularFont).SetFontSize(9)
                        .SetTextAlignment(TextAlignment.RIGHT).SetMargin(0));
                }
                canvas.Release();
            }
        }
    }
}
