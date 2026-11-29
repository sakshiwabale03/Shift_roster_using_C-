using ShiftRotationAPI.DTOs;

namespace ShiftRotationAPI.Services.Interfaces;

public interface IShiftGenerationRunService
{
    Task<List<ShiftGenerationRunDto>> GetRecentAsync();
    Task<ShiftGenerationRunDto?> GetByIdAsync(int id);
    Task<List<ShiftAssignmentDto>> GetAssignmentsAsync(int id);

    /// <summary>Deletes the run and all ShiftAssignments it created.</summary>
    Task<bool> DeleteAsync(int id);

    /// <summary>Deletes the run's assignments, then re-runs the engine for the same week/department.</summary>
    Task<RotationResultDto> RegenerateAsync(int id);
}
