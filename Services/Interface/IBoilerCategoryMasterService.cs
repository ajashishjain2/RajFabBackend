using RajFabAPI.DTOs;

namespace RajFabAPI.Services.Interface
{
    public interface IBoilerCategoryMasterService
    {
        Task<IEnumerable<BoilerCategoryMasterDto>> GetAllAsync();
        Task<BoilerCategoryMasterDto?> GetByIdAsync(Guid id);
        Task<BoilerCategoryMasterDto> CreateAsync(CreateBoilerCategoryMasterDto dto);
        Task<BoilerCategoryMasterDto?> UpdateAsync(Guid id, CreateBoilerCategoryMasterDto dto);
        Task<bool> DeleteAsync(Guid id);
    }
}
