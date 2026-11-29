namespace ShiftRotationAPI.DTOs;

public class DepartmentShiftRequirementDto
{
    public int Id { get; set; }
    public int DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public int ShiftId { get; set; }
    public string? ShiftName { get; set; }
    public int Capacity { get; set; }
}

public class DepartmentShiftRequirementCreateDto
{
    public int DepartmentId { get; set; }
    public int ShiftId { get; set; }
    public int Capacity { get; set; }
}
