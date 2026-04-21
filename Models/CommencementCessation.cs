using System.ComponentModel.DataAnnotations;

namespace RajFabAPI.Models
{
    public class CommencementCessation
    {
        [Key]
        public Guid Id { get; set; }

        [Required]
        [StringLength(50)]
        public string ApplicationType { get; set; } = string.Empty;

        [StringLength(100)]
        public string? EstablishmentRegistrationId { get; set; }

        public Guid? EstablishmentDetailId { get; set; }
        public Guid? MainOwnerDetailId { get; set; }

        [Required]
        [StringLength(50)]
        public string CommunicationAddressDivisionId { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string CommunicationAddressDistrictId { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string CommunicationAddressAreaId { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string CommunicationAddress { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string CommunicationAddressPincode { get; set; } = string.Empty;

        [Required]
        [StringLength(255)]
        public string NatureOfWork { get; set; } = string.Empty;

        [StringLength(50)]
        public string? CessationIntimationRegistrationNo { get; set; }

        public DateTime? CessationIntimationDate { get; set; }
        public DateTime? CessationIntimationEffectiveDate { get; set; }

        [Required]
        [StringLength(50)]
        public string ApproxDurationOfWork { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Status { get; set; } = string.Empty;

        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
    }
}
