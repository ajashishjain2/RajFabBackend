using Microsoft.EntityFrameworkCore;
using RajFabAPI.Data;
using RajFabAPI.DTOs;
using RajFabAPI.Models;
using RajFabAPI.Services.Interface;

namespace RajFabAPI.Services
{
    public class BoilerTypeMasterService : IBoilerTypeMasterService
    {
        private readonly ApplicationDbContext _context;

        public BoilerTypeMasterService(ApplicationDbContext context)
            => _context = context;

        public async Task<IEnumerable<BoilerTypeMasterDto>> GetAllAsync()
        {
            return await _context.BoilerTypeMasters
                .AsNoTracking()
                .Where(b => b.IsActive)
                .Include(b => b.WorkerRange)
                .OrderBy(b => b.WorkerRange.MinWorkers)
                .Select(b => new BoilerTypeMasterDto
                {
                    Id = b.Id,
                    WorkerRangeId = b.WorkerRangeId,
                    WorkerRangeLabel = b.WorkerRange.MinWorkers + " - " + b.WorkerRange.MaxWorkers
                })
                .ToListAsync();
        }

        public async Task<BoilerTypeMasterDto?> GetByIdAsync(Guid id)
        {
            return await _context.BoilerTypeMasters
                .AsNoTracking()
                .Where(b => b.Id == id && b.IsActive)
                .Include(b => b.WorkerRange)
                .Select(b => new BoilerTypeMasterDto
                {
                    Id = b.Id,
                    WorkerRangeId = b.WorkerRangeId,
                    WorkerRangeLabel = b.WorkerRange.MinWorkers + " - " + b.WorkerRange.MaxWorkers
                })
                .FirstOrDefaultAsync();
        }

        public async Task<BoilerTypeMasterDto> CreateAsync(CreateBoilerTypeMasterDto dto)
        {
            if (!await _context.WorkerRanges.AnyAsync(w => w.Id == dto.WorkerRangeId && w.IsActive))
                throw new InvalidOperationException("Invalid worker range");

            if (await _context.BoilerTypeMasters.AnyAsync(b => b.WorkerRangeId == dto.WorkerRangeId && b.IsActive))
                throw new InvalidOperationException("A boiler type for this range already exists");

            var entity = new BoilerTypeMaster
            {
                WorkerRangeId = dto.WorkerRangeId
            };

            _context.BoilerTypeMasters.Add(entity);
            await _context.SaveChangesAsync();

            return await GetByIdAsync(entity.Id)
                ?? throw new Exception("Failed to create boiler type");
        }

        public async Task<BoilerTypeMasterDto?> UpdateAsync(Guid id, CreateBoilerTypeMasterDto dto)
        {
            var entity = await _context.BoilerTypeMasters.FindAsync(id);
            if (entity == null || !entity.IsActive) return null;

            if (!await _context.WorkerRanges.AnyAsync(w => w.Id == dto.WorkerRangeId && w.IsActive))
                throw new InvalidOperationException("Invalid worker range");

            if (await _context.BoilerTypeMasters.AnyAsync(b =>
                b.WorkerRangeId == dto.WorkerRangeId && b.IsActive && b.Id != id))
                throw new InvalidOperationException("A boiler type for this range already exists");

            entity.WorkerRangeId = dto.WorkerRangeId;
            entity.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            return await GetByIdAsync(id);
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            var entity = await _context.BoilerTypeMasters.FindAsync(id);
            if (entity == null || !entity.IsActive) return false;

            entity.IsActive = false;
            entity.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
