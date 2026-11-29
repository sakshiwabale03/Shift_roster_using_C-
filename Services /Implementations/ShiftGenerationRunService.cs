using System.Text.Json;
using ShiftRotationAPI.DTOs;
using ShiftRotationAPI.Models;
using ShiftRotationAPI.Repositories.Interfaces;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Services.Implementations;

public class ShiftGenerationRunService : IShiftGenerationRunService
{
    private readonly IShiftGenerationRunRepository _runRepo;
    private readonly IShiftAssignmentRepository _assignmentRepo;
    private readonly IRotationService _rotationService;

    public ShiftGenerationRunService(
        IShiftGenerationRunRepository runRepo,
        IShiftAssignmentRepository assignmentRepo,
        IRotationService rotationService)
    {
        _runRepo = runRepo;
        _assignmentRepo = assignmentRepo;
        _rotationService = rotationService;
    }

    public async Task<List<ShiftGenerationRunDto>> GetRecentAsync()
    {
        var items = await _runRepo.GetRecentAsync();
        return items.Select(ToDto).ToList();
    }

    public async Task<ShiftGenerationRunDto?> GetByIdAsync(int id)
    {
        var item = await _runRepo.GetByIdAsync(id);
        return item == null ? null : ToDto(item);
    }

    public async Task<List<ShiftAssignmentDto>> GetAssignmentsAsync(int id)
    {
        var rows = await _assignmentRepo.GetByGenerationRunAsync(id);
        return rows.Select(a => new ShiftAssignmentDto
        {
            Id = a.Id,
            EmployeeId = a.EmployeeId,
            EmployeeName = a.Employee?.FullName,
            ShiftId = a.ShiftId,
            ShiftName = a.Shift?.Name,
            Date = a.Date,
            Status = a.Status,
            OriginalEmployeeId = a.OriginalEmployeeId,
            Notes = a.Notes
        }).ToList();
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var run = await _runRepo.GetByIdAsync(id);
        if (run == null) return false;

        await _assignmentRepo.DeleteByGenerationRunAsync(id);
        run.Status = GenerationRunStatus.Deleted;
        await _runRepo.UpdateAsync(run);
        return true;
    }

    public async Task<RotationResultDto> RegenerateAsync(int id)
    {
        var run = await _runRepo.GetByIdAsync(id);
        if (run == null) throw new InvalidOperationException("Generation run not found.");

        // wipe this run's own assignments, then re-run the engine for the same week/department
        await _assignmentRepo.DeleteByGenerationRunAsync(id);
        run.Status = GenerationRunStatus.Regenerated;
        await _runRepo.UpdateAsync(run);

        return await _rotationService.GenerateRotationAsync(new RotationRequestDto
        {
            StartDate = run.WeekStartDate,
            EndDate = run.WeekEndDate,
            DepartmentId = run.DepartmentId
        });
    }

    private static ShiftGenerationRunDto ToDto(ShiftGenerationRun r) => new()
    {
        Id = r.Id,
        DepartmentId = r.DepartmentId,
        DepartmentName = r.Department?.Name,
        WeekStartDate = r.WeekStartDate,
        WeekEndDate = r.WeekEndDate,
        GeneratedAt = r.GeneratedAt,
        AssignmentsCreated = r.AssignmentsCreated,
        UnfilledSlots = r.UnfilledSlots,
        Warnings = string.IsNullOrEmpty(r.WarningsJson) ? new List<string>() : JsonSerializer.Deserialize<List<string>>(r.WarningsJson) ?? new(),
        Status = r.Status,
        Notes = r.Notes
    };
}
