using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.Models.BoilerModels;
using RajFabAPI.Services.Interface;
using System.Text.Json;

namespace RajFabAPI.Services
{
    public class BoilerCertificateFormService : IBoilerCertificateFormService
    {
        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _environment;

        public BoilerCertificateFormService(ApplicationDbContext db, IWebHostEnvironment environment)
        {
            _db = db;
            _environment = environment;
        }

        public async Task<string> GenerateCertificateFormPdfAsync(string applicationId)
        {
            var entity = await _db.BoilerCertificateApplications
                .FirstOrDefaultAsync(x => x.ApplicationId == applicationId);

            if (entity == null)
                throw new Exception($"Certificate application {applicationId} not found");

            var uploadPath = Path.Combine(_environment.WebRootPath, "certificate-forms");
            Directory.CreateDirectory(uploadPath);

            var fileName = $"{entity.CertificateType}_{applicationId}_{DateTime.Now:yyyyMMddHHmmss}.pdf";
            var filePath = Path.Combine(uploadPath, fileName);

            // Parse the JSON data into key-value rows for the PDF
            var sections = new List<PdfSection>
            {
                new PdfSection
                {
                    Title = "Application Info",
                    Rows = new List<(string, string?)>
                    {
                        ("Application Id", entity.ApplicationId),
                        ("Certificate Type", entity.CertificateType),
                        ("Status", entity.Status),
                        ("Submitted On", entity.CreatedAt.ToString("dd/MM/yyyy HH:mm"))
                    }
                }
            };

            // Flatten the JSON data into a section
            try
            {
                using var doc = JsonDocument.Parse(entity.DataJson);
                var dataRows = new List<(string, string?)>();

                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    string value = prop.Value.ValueKind switch
                    {
                        JsonValueKind.String => prop.Value.GetString(),
                        JsonValueKind.Number => prop.Value.GetRawText(),
                        JsonValueKind.True => "Yes",
                        JsonValueKind.False => "No",
                        JsonValueKind.Null => "-",
                        _ => prop.Value.GetRawText()
                    };
                    // Convert camelCase to Title Case for display
                    var label = System.Text.RegularExpressions.Regex.Replace(
                        prop.Name, "(\\B[A-Z])", " $1");
                    label = char.ToUpper(label[0]) + label[1..];
                    dataRows.Add((label, value));
                }

                if (dataRows.Count > 0)
                {
                    sections.Add(new PdfSection
                    {
                        Title = $"{entity.CertificateType} Details",
                        Rows = dataRows
                    });
                }
            }
            catch
            {
                // If JSON parsing fails, just include raw text
                sections.Add(new PdfSection
                {
                    Title = "Application Data",
                    Rows = new List<(string, string?)> { ("Data", entity.DataJson) }
                });
            }

            string formTitle = entity.CertificateType switch
            {
                "BOE" => "Form-BOE",
                "FOE" => "Form-FOE",
                "BOAttendant" => "Form-BOA",
                "FOAttendant" => "Form-FOA",
                "BoilerComponentFitting" => "Form-BCF",
                "HazardousWorker" => "Form-HZW",
                _ => $"Form-{entity.CertificateType}"
            };

            string appTitle = entity.CertificateType switch
            {
                "BOE" => "Application for BOE Certificate",
                "FOE" => "Application for FOE Certificate",
                "BOAttendant" => "Application for BO Attendant Certificate",
                "FOAttendant" => "Application for FO Attendant Certificate",
                "BoilerComponentFitting" => "Application for Boiler Component / Fitting",
                "HazardousWorker" => "Application for Hazardous Worker Registration",
                _ => $"Application for {entity.CertificateType}"
            };

            BoilerPdfHelper.GeneratePdf(
                filePath, formTitle, "(See Indian Boilers Act, 1923)",
                appTitle, entity.ApplicationId, DateTime.Now, sections);

            return filePath;
        }
    }
}
