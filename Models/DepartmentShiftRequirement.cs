namespace ShiftRotationAPI.Models;

/// <summary>
/// Lets one department need a different headcount than another for the same
/// shift (e.g. Support needs 6 on Morning, IT needs 3). If no override row
/// exists for a (DepartmentId, ShiftId) pair, the engine falls back to the
/// Shift's own default Capacity.
/// </summary>
public class DepartmentShiftRequirement
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    public int ShiftId { get; set; }
    public Shift? Shift { get; set; }
    public int Capacity { get; set; }
}
