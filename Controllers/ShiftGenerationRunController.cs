using Microsoft.AspNetCore.Mvc;
using ShiftRotationAPI.DTOs;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ShiftGenerationRunController : ControllerBase
{
    private readonly IShiftGenerationRunService _service;
    public ShiftGenerationRunController(IShiftGenerationRunService service) => _service = service;

    /// <summary>History of every schedule generation — when it ran, for which week/department, and the result.</summary>
    [HttpGet]
    public async Task<ActionResult<List<ShiftGenerationRunDto>>> GetRecent() => Ok(await _service.GetRecentAsync());

    [HttpGet("{id}")]
    public async Task<ActionResult<ShiftGenerationRunDto>> GetById(int id)
    {
        var item = await _service.GetByIdAsync(id);
        return item == null ? NotFound() : Ok(item);
    }

    [HttpGet("{id}/assignments")]
    public async Task<ActionResult<List<ShiftAssignmentDto>>> GetAssignments(int id) =>
        Ok(await _service.GetAssignmentsAsync(id));

    /// <summary>Deletes this run and every assignment it created.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id) =>
        await _service.DeleteAsync(id) ? NoContent() : NotFound();

    /// <summary>Wipes this run's assignments and re-runs the engine for the same week/department.</summary>
    [HttpPost("{id}/regenerate")]
    public async Task<ActionResult<RotationResultDto>> Regenerate(int id)
    {
        try
        {
            return Ok(await _service.RegenerateAsync(id));
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(new { message = ex.Message });
        }
    }
}
