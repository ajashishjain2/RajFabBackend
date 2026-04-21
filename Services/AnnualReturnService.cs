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

            var folderName = "annual-return-forms";
            var folderPath = Path.Combine(_environment.WebRootPath, folderName);
            Directory.CreateDirectory(folderPath);

            var fileName = $"annual_return_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(folderPath, fileName);

            var httpContext = _httpContextAccessor.HttpContext
                    ?? throw new InvalidOperationException("HTTP context unavailable");

            var request = httpContext.Request;
            var baseUrl = _config["BaseUrl"] ?? $"{request.Scheme}://{request.Host}";

            var fileUrl = $"{baseUrl}/annual-return-forms/{fileName}";

            using var writer = new PdfWriter(filePath);
            using var pdf = new PdfDocument(writer);

            var boldFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
            var regularFont = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            pdf.AddEventHandler(PdfDocumentEvent.END_PAGE,
                new PageBorderAndFooterEventHandler(
                    boldFont, regularFont, DateOnly.FromDateTime(DateTime.Now)));

            using var document = new Document(pdf);
            document.SetMargins(45, 40, 65, 40);

            // ─────────────────── HEADER ───────────────────
            document.Add(new Paragraph("Form-25")
                .SetFont(boldFont).SetFontSize(13)
                .SetTextAlignment(TextAlignment.CENTER));

            document.Add(new Paragraph("(See rule 52)")
                .SetFont(boldFont).SetFontSize(11)
                .SetTextAlignment(TextAlignment.CENTER));

            document.Add(new Paragraph("UNIFIED ANNUAL RETURN FORM FOR THE YEAR ENDING\u2026\u2026\u2026.")
                .SetFont(boldFont).SetFontSize(11)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetUnderline()
                .SetMarginBottom(8));

            // Instructions box
            var instrTable = new Table(new float[] { 1f }).UseAllAvailableWidth()
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 1));

            var instrCell = new Cell().SetBorder(Border.NO_BORDER).SetPadding(6);
            instrCell.Add(new Paragraph(
                "Single Integrated Return to be filed On-line under the Occupational Safety, Health and Working Conditions Code, 2020, " +
                "the Code on Industrial Relations, 2020, the Code on Social Security, 2020, and the Code on Wages, 2019")
                .SetFont(boldFont).SetFontSize(9).SetTextAlignment(TextAlignment.CENTER));

            instrCell.Add(new Paragraph("Instructions to fill up the Annual Return")
                .SetFont(boldFont).SetFontSize(10).SetTextAlignment(TextAlignment.CENTER).SetUnderline().SetMarginTop(4));

            string[] instructions =
            {
                "This return is to be filled-up and furnished on or before 28\u1d57\u02b0 or 29\u1d57\u02b0 February every year.",
                "The return has two parts i.e. Part-I to be filled up by all establishments.",
                "Part-II to be filled-up by the establishments who are a Mine only in addition to Part-I.",
                "The terms Establishment and Mines shall have the same meaning as under the Occupational Safety, Health and Working Conditions Code, 2020.",
                "This return is to be filled-up in case of Contractor or manpower supplier who have engaged more than 50 workers and in case of Mines even if there is one worker employed in the relevant period."
            };

            for (int i = 0; i < instructions.Length; i++)
            {
                instrCell.Add(new Paragraph($"({i + 1})   {instructions[i]}")
                    .SetFont(regularFont).SetFontSize(9).SetMarginLeft(10));
            }

            instrTable.AddCell(instrCell);
            document.Add(instrTable);
            document.Add(new Paragraph(" ").SetFontSize(4));

            // ─────────────────── PART I HEADING ───────────────────
            document.Add(new Paragraph("Applicable to All Establishments - Part-I")
                .SetFont(boldFont).SetFontSize(10)
                .SetBackgroundColor(new DeviceRgb(230, 230, 230))
                .SetPadding(3));

            document.Add(new Paragraph("A. General Information:")
                .SetFont(boldFont).SetFontSize(10).SetPadding(2));

            // General Information table
            var generalTable = new Table(new float[] { 30f, 120f, 200f, 170f })
                .UseAllAvailableWidth()
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f));

            Cell GH(string text) => new Cell()
                .Add(new Paragraph(text).SetFont(boldFont).SetFontSize(9))
                .SetBackgroundColor(new DeviceRgb(240, 240, 240))
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                .SetPadding(4);

            Cell GC(string text, PdfFont font = null, int colspan = 1) =>
                new Cell(1, colspan)
                    .Add(new Paragraph(text ?? "—").SetFont(font ?? regularFont).SetFontSize(9))
                    .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                    .SetPadding(4);

            generalTable.AddHeaderCell(GH("Sl.\nNo."));
            generalTable.AddHeaderCell(GH("Field"));
            generalTable.AddHeaderCell(GH("Value"));
            generalTable.AddHeaderCell(GH("Instructions for filling the column"));

            // Dummy data rows
            var generalRows = new (string sl, string field, string value, string instruction)[]
            {
                ("1",  "Labour Identification Number", "EPFO1234567890",                    "EPFO, ESIC, MCA, MoLE (LIN)"),
                ("2",  "Period of the Return",         "From: 01-01-2024   To: 31-12-2024", "Period should be calendar year"),
                ("3",  "Name of the Establishment",   "Rajasthan Model Factory Pvt. Ltd.",  ""),
                ("4",  "Email ID",                     "factory@example.com",                ""),
                ("5",  "Telephone No.",                "0141-2345678",                       ""),
                ("6",  "Mobile number",                "9876543210",                         ""),
                ("7",  "Premise name",                 "Plot No. 12, Industrial Area",      ""),
                ("8",  "Sub-locality",                 "Sitapura",                           ""),
                ("9",  "District",                     "Jaipur",                             ""),
                ("10", "State",                        "Rajasthan",                          ""),
                ("11", "Pin code",                     "302022",                             ""),
                ("12", "Geo Co-ordinates",             "26.8505° N, 75.8069° E",            ""),
            };

            foreach (var row in generalRows)
            {
                generalTable.AddCell(GC(row.sl, boldFont));
                generalTable.AddCell(GC(row.field, boldFont));
                generalTable.AddCell(GC(row.value));
                generalTable.AddCell(GC(row.instruction));
            }

            // B(a) and B(b)
            generalTable.AddCell(GC("B(a).", boldFont));
            generalTable.AddCell(GC("Hours of Work in a day", boldFont));
            generalTable.AddCell(GC("8 Hours"));
            generalTable.AddCell(GC(""));

            generalTable.AddCell(GC("B(b).", boldFont));
            generalTable.AddCell(GC("Number of Shifts", boldFont));
            generalTable.AddCell(GC("2"));
            generalTable.AddCell(GC(""));

            document.Add(generalTable);
            document.Add(new Paragraph(" ").SetFontSize(4));

            // ─────────────────── SECTION C ───────────────────
            document.Add(new Paragraph("C. Details of Manpower Deployed")
                .SetFont(boldFont).SetFontSize(10)
                .SetBackgroundColor(new DeviceRgb(230, 230, 230))
                .SetPadding(3));

            // Complex manpower table
            var manpowerTable = new Table(new float[] { 90f, 35f, 35f, 40f, 30f, 35f, 35f, 40f, 30f, 35f })
                .UseAllAvailableWidth()
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f));

            Cell MC(string text, PdfFont font = null, int rowspan = 1, int colspan = 1, bool center = false) =>
                new Cell(rowspan, colspan)
                    .Add(new Paragraph(text ?? "").SetFont(font ?? regularFont).SetFontSize(8)
                        .SetTextAlignment(center ? TextAlignment.CENTER : TextAlignment.LEFT))
                    .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                    .SetPadding(3)
                    .SetVerticalAlignment(VerticalAlignment.MIDDLE);

            Cell MH(string text, int rowspan = 1, int colspan = 1) =>
                new Cell(rowspan, colspan)
                    .Add(new Paragraph(text ?? "").SetFont(boldFont).SetFontSize(8).SetTextAlignment(TextAlignment.CENTER))
                    .SetBackgroundColor(new DeviceRgb(240, 240, 240))
                    .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                    .SetPadding(3)
                    .SetVerticalAlignment(VerticalAlignment.MIDDLE);

            // Row 1: header group
            manpowerTable.AddHeaderCell(MH("Details", 2));
            manpowerTable.AddHeaderCell(MH("Directly employed", 1, 4));
            manpowerTable.AddHeaderCell(MH("Employed through Contractor", 1, 4));
            manpowerTable.AddHeaderCell(MH("Grand\nTotal", 2));

            // Row 2: skill sub-headers
            manpowerTable.AddHeaderCell(MH("Highly\nSkilled"));
            manpowerTable.AddHeaderCell(MH("Skilled"));
            manpowerTable.AddHeaderCell(MH("Semi-\nSkilled"));
            manpowerTable.AddHeaderCell(MH("Un-\nSkilled"));
            manpowerTable.AddHeaderCell(MH("Highly\nSkilled"));
            manpowerTable.AddHeaderCell(MH("Skilled"));
            manpowerTable.AddHeaderCell(MH("Semi-\nSkilled"));
            manpowerTable.AddHeaderCell(MH("Un-\nSkilled"));

            // Sub-header row: Male/Female/Transgender/Total under each skill
            manpowerTable.AddCell(MH("Skill Category"));
            for (int g = 0; g < 8; g++)
                manpowerTable.AddCell(MH("M / F / T / Total"));
            manpowerTable.AddCell(MH(""));

            // Data rows
            var manpowerRows = new[]
            {
                "(i) Maximum No. of employees employed in the establishment in any day during the year",
                "(ii) Average No. of employees employed in the establishment during the year",
                "(iii) Migrant Worker out of (ii) above",
                "(iv) Number of fixed term employee engaged",
            };

            foreach (var rowLabel in manpowerRows)
            {
                manpowerTable.AddCell(MC(rowLabel, boldFont));
                for (int col = 0; col < 8; col++)
                    manpowerTable.AddCell(MC("5 / 2 / 0 / 7", center: true));
                manpowerTable.AddCell(MC("56", center: true));
            }

            document.Add(manpowerTable);
            document.Add(new Paragraph(" ").SetFontSize(4));

            // ─────────────────── SECTION D ───────────────────
            document.Add(new Paragraph("D. Details of contractors engaged in the Establishment:")
                .SetFont(boldFont).SetFontSize(10)
                .SetBackgroundColor(new DeviceRgb(230, 230, 230))
                .SetPadding(3));

            var contractorTable = new Table(new float[] { 40f, 280f, 200f })
                .UseAllAvailableWidth()
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f));

            Cell DH(string text) => new Cell()
                .Add(new Paragraph(text).SetFont(boldFont).SetFontSize(9).SetTextAlignment(TextAlignment.CENTER))
                .SetBackgroundColor(new DeviceRgb(240, 240, 240))
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                .SetPadding(4);

            Cell DC(string text, bool center = false) => new Cell()
                .Add(new Paragraph(text ?? "—").SetFont(regularFont).SetFontSize(9)
                    .SetTextAlignment(center ? TextAlignment.CENTER : TextAlignment.LEFT))
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                .SetPadding(4);

            contractorTable.AddHeaderCell(DH("Sl. No."));
            contractorTable.AddHeaderCell(DH("Name with LIN of the Contractor"));
            contractorTable.AddHeaderCell(DH("No. of Contract Labour Engaged"));

            contractorTable.AddCell(DC("1", true));
            contractorTable.AddCell(DC("ABC Contractors Pvt. Ltd. (LIN: CTR9988776655)"));
            contractorTable.AddCell(DC("25", true));

            contractorTable.AddCell(DC("2", true));
            contractorTable.AddCell(DC("XYZ Manpower Services (LIN: CTR1122334455)"));
            contractorTable.AddCell(DC("18", true));

            document.Add(contractorTable);
            document.Add(new Paragraph(" ").SetFontSize(4));

            // ─────────────────── SECTION E ───────────────────
            document.Add(new Paragraph("E. Details of various Health and Welfare Amenities provided.")
                .SetFont(boldFont).SetFontSize(10)
                .SetBackgroundColor(new DeviceRgb(230, 230, 230))
                .SetPadding(3));

            var welfareTable = new Table(new float[] { 30f, 200f, 150f, 140f })
                .UseAllAvailableWidth()
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f));

            Cell WH(string text) => new Cell()
                .Add(new Paragraph(text).SetFont(boldFont).SetFontSize(9))
                .SetBackgroundColor(new DeviceRgb(240, 240, 240))
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                .SetPadding(4);

            Cell WC(string text, PdfFont font = null) => new Cell()
                .Add(new Paragraph(text ?? "—").SetFont(font ?? regularFont).SetFontSize(9))
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                .SetPadding(4);

            welfareTable.AddHeaderCell(WH("Sl.\nNo."));
            welfareTable.AddHeaderCell(WH("Nature of various welfare amenities provided"));
            welfareTable.AddHeaderCell(WH("Statutory (specify the statute)"));
            welfareTable.AddHeaderCell(WH("Instructions for filling"));

            var welfareRows = new (string, string, string, string)[]
            {
                ("1", "Whether facility of Canteen provided (as per section 24(v) of OSH Code, 2020)", "Tick yes or no in the box\nYes", "Applicable to all establishments where in hundred or more worker including contract labour were ordinarily employed"),
                ("2", "Crèches (as per section 67 of Code on Social Security Code, 2020 and Section 24 of the OSH Code 2020)", "Tick yes or no in the box\nNo", "Applicable to all establishments where fifty or more workers are employed"),
                ("3", "Ambulance Room (as per section 24(2)(i) of OSH Code, 2020)", "Tick yes or no in the box\nYes", "Applicable to mine, building and other construction work wherein more than five hundred workers are ordinarily employed"),
                ("4", "Safety Committee (as per Section 22(1) of OSH Code, 2020.", "Tick yes or no in the box\nYes", "Applicable to establishments and factories employing 500 workers or more, factory carrying on hazardous process and BoCW employing 250 workers or more, and mines employing 100 or more workers."),
                ("5", "Safety Officer (as per section 22(2) of OSH Code, 2020)", "No. of safety officers appointed\n2", "In case of mine 100 or more workers and in case of BoCW 250 or more workers are ordinarily employed."),
                ("6", "Qualified Medical Practitioner (as per Section 12 (2) of OSH Code 2020.", "No. of Qualified Medical Practitioner appointed.\n1", "There is no specification for minimum number of Qualified Medical Practitioner employed in establishment. However, this detail is required to have data on occupational health."),
            };

            foreach (var row in welfareRows)
            {
                welfareTable.AddCell(WC(row.Item1, boldFont));
                welfareTable.AddCell(WC(row.Item2, boldFont));
                welfareTable.AddCell(WC(row.Item3));
                welfareTable.AddCell(WC(row.Item4));
            }

            document.Add(welfareTable);
            document.Add(new Paragraph(" ").SetFontSize(4));

            // ─────────────────── SECTION F ───────────────────
            document.Add(new Paragraph("F. The Industrial Relations:")
                .SetFont(boldFont).SetFontSize(10)
                .SetBackgroundColor(new DeviceRgb(230, 230, 230))
                .SetPadding(3));

            var irTable = new Table(new float[] { 30f, 340f, 80f, 170f })
                .UseAllAvailableWidth()
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f));

            Cell FH(string text) => new Cell()
                .Add(new Paragraph(text).SetFont(boldFont).SetFontSize(9))
                .SetBackgroundColor(new DeviceRgb(240, 240, 240))
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                .SetPadding(4);

            Cell FC(string text, PdfFont font = null) => new Cell()
                .Add(new Paragraph(text ?? "—").SetFont(font ?? regularFont).SetFontSize(9))
                .SetBorder(new SolidBorder(ColorConstants.BLACK, 0.5f))
                .SetPadding(4);

            irTable.AddHeaderCell(FH(""));
            irTable.AddHeaderCell(FH(""));
            irTable.AddHeaderCell(FH(""));
            irTable.AddHeaderCell(FH("Instructions for filling"));

            var irRows = new (string sl, string question, string answer, string instruction)[]
            {
                ("1",  "Is the Works Committee has been functioning. (section 3 of IR Code, 2020)", "Yes", "Industrial establishment in which 100 or more workers are employed"),
                ("(a)", "Date of its constitution.", "15-03-2022", ""),
                ("2",  "Whether the Grievance Redressal Committee constituted (section 4 of IR Code, 2020)", "Yes", "Industrial establishment employing 20 or more workers are employed"),
                ("3",  "Number of Unions in the establishments.", "2", ""),
                ("4",  "Whether any negotiation union exist (Section 14 of IR Code, 2020)", "Yes", ""),
                ("5",  "Whether any negotiating council is constituted (Section 14 of IR Code, 2020)", "No", ""),
                ("6",  "Number of workers discharged, dismissed, retrenched or whose services were terminated during the year: Discharged: 2, Dismissed: 1, Retrenched: 3, Terminated or Removed: 1, Grand Total: 7", "", ""),
                ("7",  "Man-days lost during the year on account of", "", ""),
            };

            foreach (var row in irRows)
            {
                irTable.AddCell(FC(row.sl, boldFont));
                irTable.AddCell(FC(row.question));
                irTable.AddCell(FC(row.answer, boldFont));
                irTable.AddCell(FC(row.instruction));
            }

            document.Add(irTable);

            document.Close();

            annualReturn.ApplicationPDFUrl = fileUrl;
            await _context.SaveChangesAsync();

            return filePath;
        }

        // ─────────────────────────────────────────────────────────────────────────────
        // Generate Objection Letter — Annual Return
        // ─────────────────────────────────────────────────────────────────────────────
        public async Task<string> GenerateObjectionLetter(AnnualReturnObjectionLetterDto dto, string applicationId)
        {
            var regNo = dto?.AnnualReturnData?.ApplicationDetails?.FactoryRegistrationNumber;

            if (string.IsNullOrWhiteSpace(regNo))
                throw new Exception("Invalid factory registration number");

            // ─────────────────────────────────────────────────────────────
            // GET ESTABLISHMENT DETAIL
            // ─────────────────────────────────────────────────────────────
            var establishmentDetailId = await _context.Set<EstablishmentRegistration>()
                .Where(x => x.RegistrationNumber == regNo)
                .Select(x => x.EstablishmentDetailId)
                .FirstOrDefaultAsync();

            if (establishmentDetailId == Guid.Empty)
                throw new Exception("Establishment not found");

            var establishmentDetail = await _context.Set<EstablishmentDetail>()
                .FirstOrDefaultAsync(x => x.Id == establishmentDetailId);

            if (establishmentDetail == null)
                throw new Exception("Establishment detail not found");

            // ─────────────────────────────────────────────────────────────
            // FACTORY DATA QUERY (FIXED)
            // ─────────────────────────────────────────────────────────────
            var factoryData = await (
                 from reg in _context.Set<EstablishmentRegistration>().AsNoTracking()
                 join map in _context.Set<EstablishmentEntityMapping>().AsNoTracking()
                     on reg.EstablishmentRegistrationId equals map.EstablishmentRegistrationId
                 join f in _context.Set<FactoryDetail>().AsNoTracking()
                     on map.EntityId equals f.Id

                 join subDiv in _context.Set<SubDivision>().AsNoTracking()
                     on Guid.Parse(f.SubDivisionId) equals subDiv.Id into subDivGroups
                 from subDiv in subDivGroups.DefaultIfEmpty()

                 join dist in _context.Set<District>().AsNoTracking()
                     on subDiv.DistrictId equals dist.Id into distGroup
                 from dist in distGroup.DefaultIfEmpty()

                 where reg.RegistrationNumber == "RJ-2026239990"
                     && reg.Status == "Approved"
                     && map.EntityType == "Factory"

                 orderby reg.Version descending

                 select new
                 {
                     f.NumberOfWorker,
                     f.SanctionedLoad,
                     f.SanctionedLoadUnit,
                     f.ManufacturingType,
                     f.AddressLine1,
                     f.AddressLine2,
                     f.Area,
                     f.Pincode,
                     SubDivisionName = subDiv != null ? subDiv.Name : "",
                     DistrictName = dist != null ? dist.Name : ""
                 }
             ).FirstOrDefaultAsync();

            if (factoryData == null)
                throw new Exception("Factory data not found");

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

            var rawLoad = factoryData.SanctionedLoad ?? 0;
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
            var footerDate = DateTime.Now.ToString("dd/MM/yyyy");
            var fileName = $"objection_map_approval_{applicationId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";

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

            // ─────────────────────────────────────────────────────────────
            // HEADER
            // ─────────────────────────────────────────────────────────────
            document.Add(new Paragraph("Government of Rajasthan")
                .SetFont(boldFont).SetFontSize(14)
                .SetTextAlignment(TextAlignment.CENTER));

            document.Add(new Paragraph("Factories and Boilers Inspection Department")
                .SetFont(boldFont).SetFontSize(13)
                .SetTextAlignment(TextAlignment.CENTER));

            document.Add(new Paragraph("6-C, Jhalana Institutional Area, Jaipur, 302004")
                .SetFont(regularFont).SetFontSize(12)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetMarginBottom(10));

            // ─────────────────────────────────────────────────────────────
            // APPLICATION INFO
            // ─────────────────────────────────────────────────────────────
            var topRow = new Table(new float[] { 1f, 1f }).UseAllAvailableWidth();

            topRow.AddCell(new Cell().Add(new Paragraph($"Application No: {dto.AnnualReturnData.ApplicationDetails.ApplicationNumber}")
                .SetFont(boldFont)).SetBorder(Border.NO_BORDER));

            topRow.AddCell(new Cell().Add(new Paragraph($"Date: {footerDate}")
                .SetFont(boldFont).SetTextAlignment(TextAlignment.RIGHT))
                .SetBorder(Border.NO_BORDER));

            document.Add(topRow);

            // ─────────────────────────────────────────────────────────────
            // FACTORY ADDRESS
            // ─────────────────────────────────────────────────────────────
            document.Add(new Paragraph(establishmentDetail.EstablishmentName ?? "-")
                .SetFont(regularFont).SetFontSize(12));

            document.Add(new Paragraph(
                $"{factoryData.AddressLine1}, {factoryData.AddressLine2},\n" +
                $"{factoryData.Area}, {factoryData.SubDivisionName},\n" +
                $"{factoryData.DistrictName} - {factoryData.Pincode}"
            ).SetFont(regularFont).SetFontSize(12));

            // ─────────────────────────────────────────────────────────────
            // SUB HEADER
            // ─────────────────────────────────────────────────────────────
            document.Add(new Paragraph("Sub: Regarding approval of your Maps")
                .SetFont(regularFont));

            document.Add(new Paragraph("The details of your factory are as follows:")
                .SetFont(regularFont));

            // ─────────────────────────────────────────────────────────────
            // DETAILS TABLE
            // ─────────────────────────────────────────────────────────────
            var table = new Table(new float[] { 150f, 300f }).UseAllAvailableWidth();

            void AddRow(string key, string value)
            {
                table.AddCell(new Cell().Add(new Paragraph(key).SetFont(boldFont)));
                table.AddCell(new Cell().Add(new Paragraph(value ?? "-")));
            }

            AddRow("Manufacturing Process", factoryData.ManufacturingType);
            AddRow("Type", Type);
            AddRow("Workers", workers.ToString());
            AddRow("Power (HP)", power.ToString("0.00"));

            document.Add(table);

            // ═════════════════════════════════════════════════════════════════════════
            // Numbered objections list
            // ═════════════════════════════════════════════════════════════════════════
            var objections = JsonSerializer.Deserialize<Dictionary<string, DocumentStateDto>>(
                dto.Objections,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            var remarksList = objections
                .Where(x => x.Value.Checked)
                .Select(x => $"{x.Key}: {x.Value.Remark}")
                .ToList() ?? new List<string>();

            string finalRemarks = string.Join("\n", remarksList);

            document.Add(new Paragraph(finalRemarks)
                .SetFont(regularFont)
                .SetFontSize(12)
                .SetMarginBottom(6f));

            _ = document.Add(new Paragraph("").SetMarginBottom(10f));

            // ═════════════════════════════════════════════════════════════════════════
            // Closing line
            // ═════════════════════════════════════════════════════════════════════════
            _ = document.Add(new Paragraph(
                    "Please comply with the above observations and submit relevant details/documents")
                .SetFont(regularFont).SetFontSize(12)
                .SetMarginBottom(30f));

            // ═════════════════════════════════════════════════════════════════════════
            // Signature block (right-aligned)
            // ═════════════════════════════════════════════════════════════════════════
            var imageData = ImageDataFactory.Create("wwwroot/chief_signature.jpg");

            var sigOuterTable = new PdfTable(new float[] { 1f, 1f })
                .UseAllAvailableWidth().SetBorder(Border.NO_BORDER).SetMarginBottom(8f);

            sigOuterTable.AddCell(new PdfCell().SetBorder(Border.NO_BORDER));

            var sigCell = new PdfCell().SetBorder(Border.NO_BORDER).SetTextAlignment(TextAlignment.RIGHT);

            var innerDiv = new Div()
                .SetWidth(250)
                .SetTextAlignment(TextAlignment.CENTER)
                .SetHorizontalAlignment(HorizontalAlignment.RIGHT);

            innerDiv.Add(new PdfImage(imageData).ScaleToFit(150, 50).SetHorizontalAlignment(HorizontalAlignment.CENTER));
            innerDiv.Add(new Paragraph($"( {dto.SignatoryName} )").SetFont(regularFont).SetFontSize(12).SetMarginTop(2f));
            innerDiv.Add(new Paragraph(dto.SignatoryDesignation).SetFont(regularFont).SetFontSize(12).SetMarginTop(2f));
            innerDiv.Add(new Paragraph(dto.SignatoryLocation).SetFont(regularFont).SetFontSize(12).SetMarginTop(0f));

            sigCell.Add(innerDiv);
            sigOuterTable.AddCell(sigCell);
            document.Add(sigOuterTable);

            // ═════════════════════════════════════════════════════════════════════════
            // Footer disclaimer
            // ═════════════════════════════════════════════════════════════════════════
            var pageWidth = pdf.GetDefaultPageSize().GetWidth();
            _ = document.Add(new Paragraph(
                    "This is a computer generated certificate and bears scanned signature. No physical signature is required on this document. You " +
                    "can verify this document by visiting rajnivesh.rajasthan.gov.in or rajfab.rajasthan.gov.in and entering Application No./ID after clicking the link for " +
                    "verification on the page.")
                .SetFont(regularFont).SetFontSize(7)
                .SetFontColor(ColorConstants.GRAY)
                .SetTextAlignment(TextAlignment.JUSTIFIED)
                .SetFixedPosition(35, 33, pageWidth - 70));

            document.Close();

            // ── Save URL to AnnualReturns ───────────────────────────────────────
            var mapApp = await _context.AnnualReturns
                .FirstOrDefaultAsync(x => x.Id == applicationId);
            if (mapApp != null)
            {
                mapApp.ObjectionLetterUrl = fileUrl;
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
                IssuedAt = DateTime.TryParse(dto.IssuedAt, out var issuedAt) ? issuedAt : DateTime.Now,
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

        private async Task<string> GenerateAnnualReturnCertificatePdf(AnnualReturn application, AnnualReturnCertificateRequestDto dto, string postName, string userName)
        {
            var fileName = $"plan_approval_certificate_{DateTime.Now:yyyyMMddHHmmss}.pdf";

            var EstFullData = await _estRegService.GetFactoryDetailsByFactoryRegistrationNumberAsync(application.FactoryRegistrationNumber);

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

            var occupier = EstFullData.Factory.EmployerDetail;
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

                // ─── HEADER ──────────────────────────────────────────────────────────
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
                    .Add(new Paragraph($"Plan Application No.:-  {application.ApplicationNumber }")
                        .SetFont(boldFont).SetFontSize(10))
                    .SetBorder(Border.NO_BORDER));
                topRow.AddCell(new Cell()
                    .Add(new Paragraph($"Dated:-  {DateTime.Now.ToString("dd/MM/yyyy")}")
                        .SetFont(boldFont).SetFontSize(10).SetTextAlignment(TextAlignment.RIGHT))
                    .SetBorder(Border.NO_BORDER));
                document.Add(topRow);

                // ─── Factory name + address ───────────────────────────────────────────
                if (factory != null)
                {
                    document.Add(new Paragraph(EstFullData.EstablishmentDetail.Name ?? "-")
                        .SetFont(boldFont).SetFontSize(11).SetMarginBottom(1f));

                    var line1 = string.Join(", ", new[] { factory.AddressLine1, factory.AddressLine2 }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                    var line2 = string.Join(", ", new[] { factory.Area, factory.TehsilName, factory.SubDivisionName }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                    var line3 = string.Join(", ", new[] { factory.DistrictName, factory.Pincode }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));

                    var fullAddress = string.Join("\n", new[] { line1, line2, line3 }
                        .Where(s => !string.IsNullOrWhiteSpace(s)));

                    document.Add(new Paragraph(fullAddress)
                        .SetFont(regularFont).SetFontSize(11).SetMarginBottom(8f));
                }

                // ─── Sub heading ──────────────────────────────────────────────────────
                document.Add(new Paragraph("Sub:-  Approval of Factory Building drawings")
                    .SetFont(boldFont).SetFontSize(11).SetMarginBottom(2f));
                document.Add(new Paragraph("The details of your factory as per application, drawings and documents are shown below:-")
                    .SetFont(regularFont).SetFontSize(11).SetMarginBottom(6f));

                // ─── Details table ────────────────────────────────────────────────────
                var blackBorder = new SolidBorder(new DeviceRgb(0, 0, 0), 0.75f);

                Cell BlackCell(string text, PdfFont font, float size = 10f)
                    => new Cell()
                        .Add(new Paragraph(text ?? "-").SetFont(font).SetFontSize(size))
                        .SetBorderTop(blackBorder).SetBorderBottom(blackBorder)
                        .SetBorderLeft(blackBorder).SetBorderRight(blackBorder)
                        .SetPadding(5f);

                var detailsTable = new Table(new float[] { 150f, 350f })
                    .UseAllAvailableWidth()
                    .SetMarginBottom(10f);

                detailsTable.AddCell(BlackCell("Manufacturing Process", boldFont));
                detailsTable.AddCell(BlackCell(factory.ManufacturingDetail ?? "-", regularFont));
                detailsTable.AddCell(BlackCell("Type", boldFont));
                detailsTable.AddCell(BlackCell("-", regularFont));
                detailsTable.AddCell(BlackCell("Category", boldFont));
                detailsTable.AddCell(BlackCell(factoryTypeName ?? "-", regularFont));
                detailsTable.AddCell(BlackCell("Workers", boldFont));
                detailsTable.AddCell(BlackCell(totalWorkers.ToString(), regularFont));

                document.Add(detailsTable);

                document.Add(new Paragraph(
                        "Drawings of your factory are approved under Section 119 of The Occupational Safety Health and Working Conditions Code, 2020 with the following conditions:-")
                    .SetFont(regularFont).SetFontSize(11).SetMarginBottom(4f));

                var conditions = new[]
                {
                    "Certificate of Stability obtained from a competent person shall be submitted as per OSH Code 2020 and the rules, regulations made there under.",
                    "Disposal of the trade waste effluents shall be as per OSH Code 2020 and the rules, regulations made there under.",
                    "Disposal of the waste from latrines & urinals shall be as per OSH Code 2020 and the rules, regulations made there under.",
                    "Drinking water facilities should be provided as per OSH Code 2020 and the rules, regulations made there under.",
                    "Fire fighting arrangement should be provided as per OSH Code 2020 and the rules, regulations made there under.",
                };

                for (int i = 0; i < conditions.Length; i++)
                    document.Add(new Paragraph($"{i + 1}. {conditions[i]}")
                        .SetFont(regularFont).SetFontSize(11).SetMarginBottom(0f));

                // ─── Footer disclaimer (fixed position) ───────────────────────────────
                var pageWidth = pdf.GetDefaultPageSize().GetWidth();
                document.Add(new Paragraph(
                        "This is a computer generated certificate and bears scanned signature. No physical signature is required on this approval. You " +
                        "can verify this approval by visiting www.rajfab.rajasthan.gov.in and entering Application No./ID after clicking the link for " +
                        "verification on the page.")
                    .SetFont(regularFont).SetFontSize(6.5f)
                    .SetFontColor(ColorConstants.GRAY)
                    .SetTextAlignment(TextAlignment.JUSTIFIED)
                    .SetMultipliedLeading(1.1f)
                    .SetFixedPosition(35, 8, pageWidth - 70));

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

                // Left: ONLY LAYOUT APPROVED stamp box
                using (var stampCanvas = new Canvas(pdfCanvas,
                    new iText.Kernel.Geom.Rectangle(30f, zoneY, stampBoxWidth, zoneHeight)))
                {
                    var stampTable = new Table(new float[] { 1f }).UseAllAvailableWidth()
                        .SetBorder(new iText.Layout.Borders.SolidBorder(ColorConstants.BLACK, 1f));
                    stampTable.AddCell(new Cell()
                        .Add(new Paragraph("ONLY LAYOUT APPROVED")
                            .SetFont(_boldFont).SetFontSize(9).SetTextAlignment(TextAlignment.CENTER))
                        .Add(new Paragraph("NOTE : STRUCTURAL DESIGN/STABILITY NOT VERIFIED")
                            .SetFont(_regularFont).SetFontSize(7).SetTextAlignment(TextAlignment.CENTER))
                        .SetBorder(Border.NO_BORDER).SetPadding(6f));
                    stampCanvas.Add(stampTable);
                }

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
