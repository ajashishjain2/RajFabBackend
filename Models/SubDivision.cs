using System.ComponentModel.DataAnnotations;

namespace RajFabAPI.Models
{
    public class SubDivision
    {
        [Key]
        public Guid Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string NameHindi { get; set; } = string.Empty;

        public Guid DistrictId { get; set; }
    }
}
