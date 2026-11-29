using ShiftRotationAPI.DTOs;

namespace ShiftRotationAPI.Services.Interfaces;

public interface IRotationService
{
    Task<RotationResultDto> GenerateRotationAsync(RotationRequestDto request);

    /// <summary>
    /// Generates a schedule for exactly one Sunday–Saturday week. Pass any date
    /// that falls inside the target week — it's automatically snapped to that
    /// week's Sunday and Saturday.
    /// </summary>
    Task<RotationResultDto> GenerateWeeklyRotationAsync(WeeklyRotationRequestDto request);
}
