using ShiftRotationAPI.Models;

namespace ShiftRotationAPI.DTOs;

public class ShiftGenerationRunDto
{
    public int Id { get; set; }
    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public DateOnly WeekStartDate { get; set; }
    public DateOnly WeekEndDate { get; set; }
    public DateTime GeneratedAt { get; set; }
    public int AssignmentsCreated { get; set; }
    public int UnfilledSlots { get; set; }
    public List<string> Warnings { get; set; } = new();
    public GenerationRunStatus Status { get; set; }
    public string? Notes { get; set; }
}
