namespace ShiftRotationAPI.Models;

public enum GenerationRunStatus { Active, Deleted, Regenerated }

/// <summary>
/// One row per call to the Rotation Engine. Every ShiftAssignment it created
/// links back here via GenerationRunId, so a run can be inspected, deleted
/// (which removes its assignments), or regenerated (delete + re-run) as a
/// single traceable unit — this is the "when did we last generate, and what
/// changed" audit trail shown in the UI.
/// </summary>
public class ShiftGenerationRun
{
    public int Id { get; set; }
    public int? DepartmentId { get; set; } // null = all departments
    public Department? Department { get; set; }

    public DateOnly WeekStartDate { get; set; }
    public DateOnly WeekEndDate { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    public int AssignmentsCreated { get; set; }
    public int UnfilledSlots { get; set; }
    public string? WarningsJson { get; set; } // serialized List<string>

    public GenerationRunStatus Status { get; set; } = GenerationRunStatus.Active;
    public string? Notes { get; set; }
}
