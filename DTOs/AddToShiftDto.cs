namespace ShiftRotationAPI.DTOs;

/// <summary>
/// Manually add ONE extra employee to one specific day's shift — used for
/// traffic spikes. This is additive: it does NOT change the shift's base
/// Capacity and is allowed to exceed it intentionally.
/// </summary>
public class AddToShiftDto
{
    public int EmployeeId { get; set; }
    public int ShiftId { get; set; }
    public DateOnly Date { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Same as AddToShiftDto but for adding several employees at once (e.g. "add 2 people to the 16th's afternoon shift").</summary>
public class AddMultipleToShiftDto
{
    public List<int> EmployeeIds { get; set; } = new();
    public int ShiftId { get; set; }
    public DateOnly Date { get; set; }
    public string? Notes { get; set; }
}

public class AddToShiftResultDto
{
    public List<ShiftAssignmentDto> Added { get; set; } = new();
    public List<string> Failures { get; set; } = new(); // partial-success: one bad employee shouldn't block the rest
}
