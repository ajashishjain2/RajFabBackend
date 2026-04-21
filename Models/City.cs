namespace RajFabAPI.Models
{
    public class City
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = string.Empty;
        public string? NameHindi { get; set; }
        public Guid DistrictId { get; set; }
        public District District { get; set; } = null!;
    }
}
