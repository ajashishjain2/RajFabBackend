using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using RajFabAPI.Models;

namespace RajFabAPI.DTOs
{
    /// <summary>
    /// Annual Return Data Transfer Object for API responses
    /// </summary>
    public class AnnualReturnDto
    {
        /// <summary>
        /// Unique identifier for the annual return
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Factory Registration Number
        /// </summary>
        [Required]
        [StringLength(255)]
        public string FactoryRegistrationNumber { get; set; }

        /// <summary>
        /// Active status of the annual return
        /// </summary>
        public bool IsActive { get; set; }

        public string ApplicationNumber { get; set; }
        public string Status { get; set; }
        public string? ApplicationPDFUrl { get; set; }
        public string? ObjectionLetterUrl { get; set; }

        /// <summary>
        /// JSON form data containing annual return details
        /// </summary>
        public JsonElement FormData { get; set; }

        /// <summary>
        /// Version of the annual return (decimal 3,1 format)
        /// </summary>
        public decimal Version { get; set; }

        /// <summary>
        /// Timestamp when the record was created (UTC)
        /// </summary>
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// Timestamp when the record was last updated (UTC)
        /// </summary>
        public DateTime UpdatedAt { get; set; }

        public string? CertificatePDFUrl { get; set; }
        // public List<ApplicationHistory> ApplicationHistory { get; set; } = new List<ApplicationHistory>();
    }

    public class AnnualReturnResponseDto
    {
        public AnnualReturnDto ApplicationDetails { get; set; }
        public List<ApplicationHistory> ApplicationHistory { get; set; }
    }

    /// <summary>
    /// Request model for creating a new annual return
    /// </summary>
    public class CreateAnnualReturnRequest
    {
        /// <summary>
        /// Factory Registration Number (required)
        /// </summary>
        [Required]
        [StringLength(255)]
        public string FactoryRegistrationNumber { get; set; }

        /// <summary>
        /// Active status of the annual return
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// JSON form data containing annual return details (required)
        /// </summary>
        [Required]
        public JsonElement FormData { get; set; }
    }

    /// <summary>
    /// Request model for updating an existing annual return
    /// </summary>
    public class UpdateAnnualReturnRequest
    {
        /// <summary>
        /// Active status of the annual return (optional)
        /// </summary>
        public bool? IsActive { get; set; }

        /// <summary>
        /// JSON form data containing annual return details (optional)
        /// </summary>
        public JsonElement? FormData { get; set; }

        /// <summary>
        /// Version of the annual return (optional)
        /// </summary>
        public decimal? Version { get; set; }
    }

    public class AnnualReturnCertificateRequestDto
    {
        public string? Remarks { get; set; }
        public string StartDate { get; set; }
        public string EndDate { get; set; }
    }

    public class AnnualReturnDocumentDto
    {
        public string Id { get; set; } = string.Empty;
        public string DocumentType { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public string? FileSize { get; set; }
        public string? FileExtension { get; set; }
        public DateTime UploadedAt { get; set; }
    }

    public class AnnualReturnFormData
    {
        public string factoryRegistrationNumber { get; set; } = string.Empty;
        public string establishmentName { get; set; } = string.Empty;
        public string email { get; set; } = string.Empty;
        public string mobile { get; set; } = string.Empty;
        public string telephone { get; set; } = string.Empty;
        public string district { get; set; } = string.Empty;
        public string pincode { get; set; } = string.Empty;
        public string lin { get; set; } = string.Empty;

        public string periodFrom { get; set; } = string.Empty;
        public string periodTo { get; set; } = string.Empty;

        public string premiseName { get; set; } = string.Empty;
        public string subLocality { get; set; } = string.Empty;
        public string state { get; set; } = string.Empty;
        public string geoCoordinates { get; set; } = string.Empty;

        public string hoursPerDay { get; set; } = string.Empty;
        public string numberOfShifts { get; set; } = string.Empty;

        public Manpower manpower { get; set; } = new();
        public List<Contractor> contractors { get; set; } = new();
        public HealthWelfare healthWelfare { get; set; } = new();
        public IndustrialRelations industrialRelations { get; set; } = new();
        public Maternity maternity { get; set; } = new();
        public Bonus bonus { get; set; } = new();
        public Accidents accidents { get; set; } = new();
        public List<AccidentDetail> accidentDetails { get; set; } = new();
    }

    public class Manpower
    {
        public ManpowerCategory maxEmployees { get; set; } = new();
        public ManpowerCategory avgEmployees { get; set; } = new();
        public ManpowerCategory migrantWorkers { get; set; } = new();
        public ManpowerCategory fixedTerm { get; set; } = new();
    }

    public class ManpowerCategory
    {
        public ManpowerDetail direct { get; set; } = new();
        public ManpowerDetail contractor { get; set; } = new();
        public int grandTotal { get; set; }
    }

    public class ManpowerDetail
    {
        public int male { get; set; }
        public int female { get; set; }
        public int transgender { get; set; }
        public int total { get; set; }
    }

    public class Contractor
    {
        public string contractorName { get; set; } = string.Empty;
        public string linNo { get; set; } = string.Empty;
        public string labourCount { get; set; } = string.Empty;
    }

    public class HealthWelfare
    {
        public string canteen { get; set; } = string.Empty;
        public string creches { get; set; } = string.Empty;
        public string ambulanceRoom { get; set; } = string.Empty;
        public string safetyCommittee { get; set; } = string.Empty;
        public string safetyOfficers { get; set; } = string.Empty;
        public string medicalPractitioners { get; set; } = string.Empty;
    }

    public class IndustrialRelations
    {
        public string worksCommittee { get; set; } = string.Empty;
        public string worksCommitteeDate { get; set; } = string.Empty;
        public string grievanceCommittee { get; set; } = string.Empty;
        public string numberOfUnions { get; set; } = string.Empty;
        public string negotiationUnion { get; set; } = string.Empty;
        public string negotiationCouncil { get; set; } = string.Empty;

        public string discharged { get; set; } = string.Empty;
        public string dismissed { get; set; } = string.Empty;
        public string retrenched { get; set; } = string.Empty;
        public string terminated { get; set; } = string.Empty;

        public Strike strike { get; set; } = new();
        public Lockout lockout { get; set; } = new();
        public RetrenchmentLayoff retrenchmentLayoff { get; set; } = new();
    }

    public class Strike
    {
        public string period { get; set; } = string.Empty;
        public string mandaysLost { get; set; } = string.Empty;
        public string moneyLost { get; set; } = string.Empty;
    }

    public class Lockout
    {
        public string period { get; set; } = string.Empty;
        public string mandaysLost { get; set; } = string.Empty;
        public string moneyLost { get; set; } = string.Empty;
    }

    public class RetrenchmentLayoff
    {
        public string personsRetrenched { get; set; } = string.Empty;
        public string paymentDetails { get; set; } = string.Empty;
        public string workersLaidOff { get; set; } = string.Empty;
        public string mandaysLostLayoff { get; set; } = string.Empty;
    }

    public class Maternity
    {
        public string femaleEmployees { get; set; } = string.Empty;
        public string maternityLeave { get; set; } = string.Empty;
        public string medicalBonus { get; set; } = string.Empty;
        public string wageDeductions { get; set; } = string.Empty;
    }

    public class Bonus
    {
        public string employeesCovered { get; set; } = string.Empty;
        public string totalAmount { get; set; } = string.Empty;
        public string paidDate { get; set; } = string.Empty;
    }

    public class Accidents
    {
        public string totalAccidents { get; set; } = string.Empty;
        public string fatalAccidentsNames { get; set; } = string.Empty;
        public string dangerousOccurrences { get; set; } = string.Empty;
        public string notifiableDiseases { get; set; } = string.Empty;
    }

    public class AccidentDetail
    {
        public string description { get; set; } = string.Empty;
        public string mandaysLost { get; set; } = string.Empty;
        public string productionLost { get; set; } = string.Empty;
    }
}
