using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RajFabAPI.Models
{
    public class FeeStructure
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string FormCategory { get; set; } = string.Empty;

        [StringLength(150)]
        public string? CategorySubType { get; set; }

        [Required]
        [StringLength(150)]
        public string FormType { get; set; } = string.Empty;

        public long MinHPInstalled { get; set; }
        public long MaxHPInstalled { get; set; }
        public long MinPerson { get; set; }
        public long MaxPerson { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal BaseFees { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal AmendmentFees { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal FirstTimeRegistrationExtraFees { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal LicenseLateFees { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TransmittingFees { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
