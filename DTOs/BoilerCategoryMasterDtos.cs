namespace RajFabAPI.DTOs
{
    public class BoilerCategoryMasterDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public Guid BoilerTypeMasterId { get; set; }
        public string BoilerTypeMasterName { get; set; } = string.Empty;
        public string WorkerRangeLabel { get; set; } = string.Empty;
    }

    public class CreateBoilerCategoryMasterDto
    {
        public string Name { get; set; } = string.Empty;
        public Guid BoilerTypeMasterId { get; set; }
    }
}
