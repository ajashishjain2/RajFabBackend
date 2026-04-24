using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RajFabAPI.Models.BoilerModels
{
    public class BoilerCertificateApplication
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [StringLength(100)]
        public string ApplicationId { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string CertificateType { get; set; } = string.Empty; // BOE, FOE, BOAttendant, FOAttendant, BoilerComponentFitting, BoilerManufactureDrawing, HazardousWorker

        [Required]
        public Guid UserId { get; set; }

        [Column(TypeName = "nvarchar(max)")]
        public string DataJson { get; set; } = "{}";

        [StringLength(20)]
        public string Status { get; set; } = "Submitted";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public string? ApplicationPDFUrl { get; set; }
        public bool IsESignCompleted { get; set; } = false;
        public bool IsPaymentCompleted { get; set; } = false;
    }
}
