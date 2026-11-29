using Microsoft.AspNetCore.Mvc;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ExportController : ControllerBase
{
    private readonly IScheduleExportService _service;
    public ExportController(IScheduleExportService service) => _service = service;

    /// <summary>Download a finalized schedule as .xlsx — grid view + flat assignment list, for a custom date range.</summary>
    [HttpGet("schedule")]
    public async Task<IActionResult> ExportSchedule([FromQuery] DateOnly start, [FromQuery] DateOnly end, [FromQuery] int? departmentId)
    {
        if (end < start) return BadRequest(new { message = "End date cannot be before start date." });

        var bytes = await _service.ExportScheduleAsync(start, end, departmentId);
        var fileName = $"Schedule_{start:yyyyMMdd}_to_{end:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    /// <summary>Download one Sunday-Saturday week as .xlsx — pass any date inside that week.</summary>
    [HttpGet("schedule/week")]
    public async Task<IActionResult> ExportWeek([FromQuery] DateOnly weekOf, [FromQuery] int? departmentId)
    {
        var sunday = weekOf.AddDays(-(int)weekOf.DayOfWeek);
        var saturday = sunday.AddDays(6);
        var bytes = await _service.ExportScheduleAsync(sunday, saturday, departmentId);
        var fileName = $"Schedule_Week_{sunday:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}
