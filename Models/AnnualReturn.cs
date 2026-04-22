using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RajFabAPI.Models
{
    public class AnnualReturn
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Column(TypeName = "nvarchar(max)")]
        public string FormData { get; set; } = string.Empty;

        [Required]
        [StringLength(255)]
        public string FactoryRegistrationNumber { get; set; }

        [Required]
        [StringLength(50)]
        public string ApplicationNumber { get; set; }

        [StringLength(500)]
        public string ApplicationPDFUrl { get; set; } = string.Empty;

        [StringLength(500)]
        public string? ObjectionLetterUrl { get; set; } = string.Empty;

        [StringLength(50)]
        public string Status { get; set; } = "Pending"; // Pending, Approved, Rejected

        public bool IsActive { get; set; } = true;

        [Column(TypeName = "decimal(3,1)")]
        public decimal Version { get; set; } = 1.0m;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
