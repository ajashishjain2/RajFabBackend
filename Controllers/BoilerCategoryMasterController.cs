using Microsoft.AspNetCore.Mvc;
using RajFabAPI.DTOs;
using RajFabAPI.Services.Interface;

namespace RajFabAPI.Controllers
{
    [ApiController]
    [Route("api/boiler-category-master")]
    public class BoilerCategoryMasterController : ControllerBase
    {
        private readonly IBoilerCategoryMasterService _service;

        public BoilerCategoryMasterController(IBoilerCategoryMasterService service)
            => _service = service;

        [HttpGet]
        public async Task<IActionResult> GetAll()
            => Ok(new { success = true, data = await _service.GetAllAsync() });

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var result = await _service.GetByIdAsync(id);
            if (result == null)
                return NotFound(new { success = false, message = "Boiler category not found" });
            return Ok(new { success = true, data = result });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateBoilerCategoryMasterDto dto)
        {
            try
            {
                return Ok(new { success = true, data = await _service.CreateAsync(dto) });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("{id}/update")]
        public async Task<IActionResult> Update(Guid id, [FromBody] CreateBoilerCategoryMasterDto dto)
        {
            try
            {
                var result = await _service.UpdateAsync(id, dto);
                if (result == null)
                    return NotFound(new { success = false, message = "Boiler category not found" });
                return Ok(new { success = true, data = result });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("{id}/delete")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var success = await _service.DeleteAsync(id);
            if (!success)
                return NotFound(new { success = false, message = "Boiler category not found" });
            return Ok(new { success = true });
        }
    }
}
