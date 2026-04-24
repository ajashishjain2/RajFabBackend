using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.Models;

namespace RajFabAPI.Services
{
    /// <summary>
    /// Central helper that every Boiler-family Save/Submit flow uses to
    /// auto-generate the 3 PDFs (Application, Objection, Certificate) and
    /// persist the corresponding ApplicationObjectionLetter + Certificate rows.
    ///
    /// The helper NEVER throws – all failures are swallowed so they can never
    /// block the submission pipeline.
    /// </summary>
    public static class BoilerAutoPdfHelper
    {
        /// <summary>
        /// Builds a default BoilerObjectionLetterDto that every *.GenerateObjectionLetter
        /// method understands. The fields that are not applicable to a module are simply "-".
        /// </summary>
        public static BoilerObjectionLetterDto BuildDefaultObjectionDto(
            string applicationId,
            string? registrationNo,
            string ownerName = "Applicant",
            string address = "-",
            string boilerType = "-",
            string boilerCategory = "-")
        {
            return new BoilerObjectionLetterDto
            {
                ApplicationId = applicationId,
                Date = DateTime.Today,
                BoilerRegistrationNo = registrationNo ?? "-",
                OwnerName = ownerName,
                Address = address,
                BoilerType = boilerType,
                BoilerCategory = boilerCategory,
                Objections = new List<string>
                {
                    "Auto-generated objection placeholder. Please verify submitted documents.",
                    "Any additional clarifications will be appended once the inspector reviews this application."
                },
                SignatoryName = "Chief Inspector of Boilers",
                SignatoryDesignation = "Chief Inspector of Boilers",
                SignatoryLocation = "Jaipur"
            };
        }

        /// <summary>
        /// Insert/Update a row in ApplicationObjectionLetters for this application.
        /// Uses Subject = "AUTO_GENERATED" so we don't duplicate per submission.
        /// </summary>
        public static async Task SaveObjectionRecordAsync(
            ApplicationDbContext db,
            string applicationId,
            string moduleName,
            string fileUrl,
            string? generatedByName = "System")
        {
            try
            {
                var existing = await db.ApplicationObjectionLetters
                    .FirstOrDefaultAsync(o => o.ApplicationId == applicationId
                                           && o.Subject == "AUTO_GENERATED");

                if (existing != null)
                {
                    existing.FileUrl = fileUrl;
                    existing.CreatedDate = DateTime.Now;
                }
                else
                {
                    db.ApplicationObjectionLetters.Add(new ApplicationObjectionLetter
                    {
                        ApplicationId = applicationId,
                        ModuleName = moduleName,
                        FileUrl = fileUrl,
                        Subject = "AUTO_GENERATED",
                        GeneratedBy = "system",
                        GeneratedByName = generatedByName,
                        SignatoryDesignation = "Chief Inspector of Boilers",
                        SignatoryLocation = "Jaipur",
                        Version = 1,
                        CreatedDate = DateTime.Now
                    });
                }

                await db.SaveChangesAsync();
            }
            catch
            {
                /* never block submission */
            }
        }

        /// <summary>
        /// Insert/Update a row in Certificates for this application.
        /// Uses Remarks = "AUTO_GENERATED" so we don't duplicate per submission.
        /// </summary>
        public static async Task SaveCertificateRecordAsync(
            ApplicationDbContext db,
            string applicationId,
            string registrationNo,
            string certUrl,
            Guid? moduleId = null)
        {
            try
            {
                var existing = await db.Certificates
                    .FirstOrDefaultAsync(c => c.ApplicationId == applicationId
                                           && c.Remarks == "AUTO_GENERATED");

                if (existing != null)
                {
                    existing.CertificateUrl = certUrl;
                    existing.IssuedAt = DateTime.Now;
                }
                else
                {
                    db.Certificates.Add(new Certificate
                    {
                        RegistrationNumber = registrationNo,
                        StartDate = DateTime.Now,
                        EndDate = DateTime.Now.AddYears(1),
                        IssuedAt = DateTime.Now,
                        Status = "Issued",
                        ModuleId = moduleId ?? Guid.Empty,
                        CertificateVersion = 1.0m,
                        ApplicationId = applicationId,
                        CertificateUrl = certUrl,
                        Remarks = "AUTO_GENERATED"
                    });
                }

                await db.SaveChangesAsync();
            }
            catch
            {
                /* never block submission */
            }
        }

        /// <summary>
        /// Runs the objection + certificate generators for the current application
        /// (the Application PDF is generated by the caller BEFORE this – it's the
        /// existing Generate*PdfAsync call that every service already has).
        ///
        /// Every step is guarded so a failure here can NEVER propagate up.
        /// </summary>
        public static async Task GenerateObjectionAndCertificateAsync(
            ApplicationDbContext db,
            string applicationId,
            string? registrationNo,
            string moduleName,
            Func<BoilerObjectionLetterDto, string, Task<string>> generateObjection,
            Func<string, string, string, Task<string>> generateCertificate,
            string ownerName = "Applicant",
            string address = "-",
            string boilerType = "-",
            string boilerCategory = "-",
            Guid? moduleId = null)
        {
            if (string.IsNullOrWhiteSpace(applicationId)) return;

            // ── Objection Letter ──
            try
            {
                var dto = BuildDefaultObjectionDto(applicationId, registrationNo,
                    ownerName, address, boilerType, boilerCategory);
                var objUrl = await generateObjection(dto, applicationId);
                if (!string.IsNullOrEmpty(objUrl))
                    await SaveObjectionRecordAsync(db, applicationId, moduleName, objUrl);
            }
            catch
            {
                /* never block submission */
            }

            // ── Certificate ──
            try
            {
                var certUrl = await generateCertificate(applicationId, "Inspector", "System");
                if (!string.IsNullOrEmpty(certUrl))
                    await SaveCertificateRecordAsync(db, applicationId,
                        registrationNo ?? applicationId, certUrl, moduleId);
            }
            catch
            {
                /* never block submission */
            }
        }
    }
}
