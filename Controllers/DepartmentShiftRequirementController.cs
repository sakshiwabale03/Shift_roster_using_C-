using Microsoft.AspNetCore.Mvc;
using ShiftRotationAPI.DTOs;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DepartmentShiftRequirementController : ControllerBase
{
    private readonly IDepartmentShiftRequirementService _service;
    public DepartmentShiftRequirementController(IDepartmentShiftRequirementService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<List<DepartmentShiftRequirementDto>>> GetAll() => Ok(await _service.GetAllAsync());

    [HttpGet("department/{departmentId}")]
    public async Task<ActionResult<List<DepartmentShiftRequirementDto>>> GetByDepartment(int departmentId) =>
        Ok(await _service.GetByDepartmentAsync(departmentId));

    [HttpPost]
    public async Task<ActionResult<DepartmentShiftRequirementDto>> Create(DepartmentShiftRequirementCreateDto dto) =>
        Ok(await _service.CreateAsync(dto));

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, DepartmentShiftRequirementCreateDto dto) =>
        await _service.UpdateAsync(id, dto) ? NoContent() : NotFound();

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id) =>
        await _service.DeleteAsync(id) ? NoContent() : NotFound();
}
