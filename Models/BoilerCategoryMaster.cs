namespace RajFabAPI.Models
{
    public class BoilerCategoryMaster
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = string.Empty;

        public Guid BoilerTypeMasterId { get; set; }
        public BoilerTypeMaster BoilerTypeMaster { get; set; } = null!;

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
