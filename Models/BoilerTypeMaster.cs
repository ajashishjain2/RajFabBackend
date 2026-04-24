namespace RajFabAPI.Models
{
    public class BoilerTypeMaster
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string? Name { get; set; }

        public Guid WorkerRangeId { get; set; }
        public WorkerRange WorkerRange { get; set; } = null!;

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
