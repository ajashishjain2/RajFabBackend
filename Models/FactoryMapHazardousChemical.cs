using System.ComponentModel.DataAnnotations;

namespace RajFabAPI.Models
{
    public class FactoryMapHazardousChemical
    {
        [Key]
        [StringLength(450)]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [StringLength(450)]
        public string FactoryMapApprovalId { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string ChemicalName { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string ChemicalType { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Comments { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
