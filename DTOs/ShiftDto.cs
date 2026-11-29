namespace ShiftRotationAPI.DTOs;

public class ShiftDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int Capacity { get; set; }
    public int? DepartmentId { get; set; }   // null = shared/global shift
    public string? DepartmentName { get; set; }
}

public class ShiftCreateDto
{
    public string Name { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int Capacity { get; set; }
    public int? DepartmentId { get; set; }
}
