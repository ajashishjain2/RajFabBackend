using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.Models;
using RajFabAPI.Services.Interface;

namespace RajFabAPI.Services
{
    public class BoilerCategoryMasterService : IBoilerCategoryMasterService
    {
        private readonly ApplicationDbContext _context;

        public BoilerCategoryMasterService(ApplicationDbContext context)
            => _context = context;

        public async Task<IEnumerable<BoilerCategoryMasterDto>> GetAllAsync()
        {
            return await _context.BoilerCategoryMasters
                .AsNoTracking()
                .Where(b => b.IsActive)
                .Include(b => b.BoilerTypeMaster).ThenInclude(t => t.WorkerRange)
                .OrderBy(b => b.Name)
                .Select(b => new BoilerCategoryMasterDto
                {
                    Id = b.Id,
                    Name = b.Name,
                    BoilerTypeMasterId = b.BoilerTypeMasterId,
                    BoilerTypeMasterName = b.BoilerTypeMaster.Name,
                    WorkerRangeLabel = b.BoilerTypeMaster.WorkerRange.MinWorkers + " - " + b.BoilerTypeMaster.WorkerRange.MaxWorkers
                })
                .ToListAsync();
        }

        public async Task<BoilerCategoryMasterDto?> GetByIdAsync(Guid id)
        {
            return await _context.BoilerCategoryMasters
                .AsNoTracking()
                .Where(b => b.Id == id && b.IsActive)
                .Include(b => b.BoilerTypeMaster).ThenInclude(t => t.WorkerRange)
                .Select(b => new BoilerCategoryMasterDto
                {
                    Id = b.Id,
                    Name = b.Name,
                    BoilerTypeMasterId = b.BoilerTypeMasterId,
                    BoilerTypeMasterName = b.BoilerTypeMaster.Name,
                    WorkerRangeLabel = b.BoilerTypeMaster.WorkerRange.MinWorkers + " - " + b.BoilerTypeMaster.WorkerRange.MaxWorkers
                })
                .FirstOrDefaultAsync();
        }

        public async Task<BoilerCategoryMasterDto> CreateAsync(CreateBoilerCategoryMasterDto dto)
        {
            if (!await _context.BoilerTypeMasters.AnyAsync(t => t.Id == dto.BoilerTypeMasterId && t.IsActive))
                throw new InvalidOperationException("Invalid boiler type");

            var entity = new BoilerCategoryMaster
            {
                Name = dto.Name,
                BoilerTypeMasterId = dto.BoilerTypeMasterId
            };

            _context.BoilerCategoryMasters.Add(entity);
            await _context.SaveChangesAsync();

            return await GetByIdAsync(entity.Id)
                ?? throw new Exception("Failed to create boiler category");
        }

        public async Task<BoilerCategoryMasterDto?> UpdateAsync(Guid id, CreateBoilerCategoryMasterDto dto)
        {
            var entity = await _context.BoilerCategoryMasters.FindAsync(id);
            if (entity == null || !entity.IsActive) return null;

            if (!await _context.BoilerTypeMasters.AnyAsync(t => t.Id == dto.BoilerTypeMasterId && t.IsActive))
                throw new InvalidOperationException("Invalid boiler type");

            entity.Name = dto.Name;
            entity.BoilerTypeMasterId = dto.BoilerTypeMasterId;
            entity.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            return await GetByIdAsync(id);
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var entity = await _context.BoilerCategoryMasters.FindAsync(id);
            if (entity == null || !entity.IsActive) return false;

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
