namespace RajFabAPI.DTOs
{
    public class BoilerTypeMasterDto
    {
        public Guid Id { get; set; }
        public Guid WorkerRangeId { get; set; }
        public string WorkerRangeLabel { get; set; } = string.Empty;
    }

    public class CreateBoilerTypeMasterDto
    {
        public Guid WorkerRangeId { get; set; }
    }
}
