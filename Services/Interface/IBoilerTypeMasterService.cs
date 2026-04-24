using RajFabAPI.DTOs;

namespace RajFabAPI.Services.Interface
{
    public interface IBoilerTypeMasterService
    {
        Task<IEnumerable<BoilerTypeMasterDto>> GetAllAsync();
        Task<BoilerTypeMasterDto?> GetByIdAsync(Guid id);
        Task<BoilerTypeMasterDto> CreateAsync(CreateBoilerTypeMasterDto dto);
        Task<BoilerTypeMasterDto?> UpdateAsync(Guid id, CreateBoilerTypeMasterDto dto);
        Task<bool> DeleteAsync(Guid id);
    }
}
