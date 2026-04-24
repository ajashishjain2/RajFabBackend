using System.ComponentModel.DataAnnotations;
using RajFabAPI.Models;

namespace RajFabAPI.DTOs
{
    public class CreateSMTCRegistrationDto
    {
        public string? FactoryRegistrationNo { get; set; }

        public SMTCFactoryDto? Factory { get; set; }

        public SMTCFacilityDto? Facility { get; set; }

        public List<SMTCTrainerDto> Trainers { get; set; } = new();

        // Helpers for service layer
        public string? GetFactoryRegistrationNo() => FactoryRegistrationNo ?? Factory?.FactoryRegistrationNo;
        public bool GetTrainingCenterAvailable() => Facility?.TrainingCenterAvailable == true;
        public int? GetSeatingCapacity() => Facility?.SeatingCapacity;
        public string? GetTrainingCenterPhotoPath() => Facility?.TrainingCenterPhotoPath;
        public bool? GetAudioVideoFacility() => Facility?.AudioVideoFacility;
        public string? GetComments() => Facility?.Comments;
    }

    public class SMTCFacilityDto
    {
        public bool? TrainingCenterAvailable { get; set; }
        public int? SeatingCapacity { get; set; }
        public string? TrainingCenterPhotoPath { get; set; }
        public bool? AudioVideoFacility { get; set; }
        public string? Comments { get; set; }
    }

    public class SMTCFactoryDto
    {
        public string? FactoryRegistrationNo { get; set; }
        public string? FactoryName { get; set; }
        public string? FactoryAddress { get; set; }
        public string? FactoryArea { get; set; }
        public string? FactoryDistrict { get; set; }
        public string? FactoryManagerName { get; set; }
        public string? FactoryManagerMobile { get; set; }
    }

    public class SMTCTrainerDto
    {
        [Required]
        public string TrainerName { get; set; } = null!;

        public int? TotalYearsExperience { get; set; }

        public string? Mobile { get; set; }

        public string? PhotoPath { get; set; }

        public string? DegreeDocumentPath { get; set; }

        public List<SMTCEducationDto> EducationDetails { get; set; } = new();
    }

    public class SMTCEducationDto
    {
        [Required]
        public string EducationType { get; set; } = null!;
        // Qualification / Engineering

        public string? Course { get; set; }

        public string? Degree { get; set; }

        public string? UniversityCollege { get; set; }

        public int? PassingYear { get; set; }

        public string? Specialization { get; set; }
    }
    public class SMTCRegistrationDetailsDto
    {
        public string? ApplicationId { get; set; }

        public string? SMTCRegistrationNo { get; set; }

        public string? FactoryRegistrationNo { get; set; }

        public bool TrainingCenterAvailable { get; set; }

        public int? SeatingCapacity { get; set; }

        public string? TrainingCenterPhotoPath { get; set; }

        public bool? AudioVideoFacility { get; set; }

        public string? Comments { get; set; }

        public string? Type { get; set; }

        public string? Status { get; set; }

        public decimal Version { get; set; }

        public DateTime? ValidUpto { get; set; }

        public List<SMTCTrainerDto> Trainers { get; set; } = new();

        public string? ApplicationPDFUrl { get; set; }
        public string? ObjectionLetterUrl { get; set; }
        public string? CertificateUrl { get; set; }

        public List<ApplicationHistory> ApplicationHistory { get; set; } = new();
        public List<Transaction> TransactionHistory { get; set; } = new();
    }
}
