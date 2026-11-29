using ShiftRotationAPI.DTOs;
using ShiftRotationAPI.Models;
using ShiftRotationAPI.Repositories.Interfaces;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Services.Implementations;

public class ManualOverrideService : IManualOverrideService
{
    private readonly IShiftAssignmentRepository _assignmentRepo;
    private readonly IEmployeeRepository _employeeRepo;
    private readonly IShiftRepository _shiftRepo;
    private readonly ILeaveRequestRepository _leaveRepo;
    private readonly IShiftPreferenceRepository _preferenceRepo;

    public ManualOverrideService(
        IShiftAssignmentRepository assignmentRepo,
        IEmployeeRepository employeeRepo,
        IShiftRepository shiftRepo,
        ILeaveRequestRepository leaveRepo,
        IShiftPreferenceRepository preferenceRepo)
    {
        _assignmentRepo = assignmentRepo;
        _employeeRepo = employeeRepo;
        _shiftRepo = shiftRepo;
        _leaveRepo = leaveRepo;
        _preferenceRepo = preferenceRepo;
    }

    public async Task<EmergencyLeaveResultDto> ReportEmergencyLeaveAsync(EmergencyLeaveDto dto)
    {
        var result = new EmergencyLeaveResultDto();

        var todaysAssignments = await _assignmentRepo.GetByEmployeeAsync(dto.EmployeeId, dto.Date, dto.Date);
        var scheduledToday = todaysAssignments.Where(a => a.Status != AssignmentStatus.Vacant).ToList();

        if (!scheduledToday.Any())
        {
            result.Message = "No shift assignment found for this employee on this date — nothing to vacate.";
            return result;
        }

        await _leaveRepo.AddAsync(new LeaveRequest
        {
            EmployeeId = dto.EmployeeId,
            StartDate = dto.Date.ToDateTime(TimeOnly.MinValue),
            EndDate = dto.Date.ToDateTime(TimeOnly.MinValue),
            Reason = dto.Reason ?? "Emergency / on-spot leave",
            Status = LeaveStatus.Approved
        });

        var absentEmployee = await _employeeRepo.GetByIdAsync(dto.EmployeeId);
        var manager = await _employeeRepo.GetManagerAsync(absentEmployee?.DepartmentId);

        foreach (var assignment in scheduledToday)
        {
            assignment.OriginalEmployeeId = assignment.EmployeeId;

            if (manager != null)
            {
                // Immediate stopgap: the manager covers the slot so coverage is never left empty.
                // The lead can then swap themselves out for a real replacement via /reassign.
                assignment.EmployeeId = manager.Id;
                assignment.Status = AssignmentStatus.CoveredByManager;
                assignment.Notes = $"{dto.Reason ?? "Sudden leave"} — auto-covered by manager {manager.FullName}, pending permanent replacement";
            }
            else
            {
                // No manager configured anywhere — fall back to a plain vacant slot.
                assignment.EmployeeId = null;
                assignment.Status = AssignmentStatus.Vacant;
                assignment.Notes = dto.Reason ?? "Emergency leave — awaiting manual replacement (no manager configured)";
            }

            await _assignmentRepo.UpdateAsync(assignment);
        }

        var shift = await _shiftRepo.GetByIdAsync(scheduledToday.First().ShiftId);

        result.VacatedAssignments = scheduledToday.Select(a => new ShiftAssignmentDto
        {
            Id = a.Id,
            EmployeeId = a.EmployeeId,
            EmployeeName = manager?.FullName,
            ShiftId = a.ShiftId,
            ShiftName = shift?.Name,
            Date = a.Date,
            Status = a.Status,
            OriginalEmployeeId = a.OriginalEmployeeId,
            OriginalEmployeeName = absentEmployee?.FullName,
            Notes = a.Notes
        }).ToList();

        result.SuggestedReplacements = await GetReplacementCandidatesAsync(scheduledToday.First().Id);

        result.Message = manager != null
            ? $"{scheduledToday.Count} shift(s) for {absentEmployee?.FullName} on {dto.Date:yyyy-MM-dd} are temporarily covered by manager {manager.FullName}. Review suggested replacements and call /api/manualoverride/reassign to hand it to a permanent replacement."
            : $"{scheduledToday.Count} shift(s) vacated for {absentEmployee?.FullName} on {dto.Date:yyyy-MM-dd} — no manager is configured to auto-cover (mark an employee IsManager=true). Review suggested replacements and call /api/manualoverride/reassign.";

        return result;
    }

    public async Task<List<ReplacementCandidateDto>> GetReplacementCandidatesAsync(int assignmentId)
    {
        var assignment = await _assignmentRepo.GetByIdAsync(assignmentId);
        if (assignment == null) return new List<ReplacementCandidateDto>();

        var shift = await _shiftRepo.GetByIdAsync(assignment.ShiftId);
        if (shift == null) return new List<ReplacementCandidateDto>();

        int? departmentId = null;
        if (assignment.OriginalEmployeeId.HasValue)
        {
            var originalEmployee = await _employeeRepo.GetByIdAsync(assignment.OriginalEmployeeId.Value);
            departmentId = originalEmployee?.DepartmentId;
        }

        var pool = await _employeeRepo.GetActiveEmployeesAsync(departmentId);

        var onLeaveToday = (await _leaveRepo.GetApprovedLeaveInRangeAsync(assignment.Date, assignment.Date))
            .Select(l => l.EmployeeId).ToHashSet();

        var assignedElsewhereToday = (await _assignmentRepo.GetByDateAsync(assignment.Date))
            .Where(a => a.Id != assignment.Id && a.EmployeeId.HasValue)
            .Select(a => a.EmployeeId!.Value).ToHashSet();

        bool isNightShift = shift.Name.Equals("Night", StringComparison.OrdinalIgnoreCase);

        var allPreferences = await _preferenceRepo.GetAllAsync();

        var weekStart = assignment.Date.AddDays(-(int)assignment.Date.DayOfWeek); // that week's Sunday
        var candidates = new List<ReplacementCandidateDto>();

        foreach (var emp in pool)
        {
            if (emp.IsManager) continue; // don't suggest swapping the manager back in as a "candidate"
            if (onLeaveToday.Contains(emp.Id)) continue;
            if (assignedElsewhereToday.Contains(emp.Id)) continue;
            if (isNightShift && !emp.IsNightEligible) continue;

            var recentAssignments = await _assignmentRepo.GetByEmployeeAsync(emp.Id, weekStart, assignment.Date);
            var shiftsThisWeek = recentAssignments.Count(a => a.Status != AssignmentStatus.Vacant);
            if (shiftsThisWeek >= 5) continue; // already at the weekly cap

            var prefers = allPreferences.Any(p => p.EmployeeId == emp.Id && p.ShiftId == shift.Id &&
                                                   (p.DayOfWeek == null || p.DayOfWeek == assignment.Date.DayOfWeek));

            candidates.Add(new ReplacementCandidateDto
            {
                EmployeeId = emp.Id,
                FullName = emp.FullName,
                ProficiencyLevel = emp.ProficiencyLevel.ToString(),
                ShiftsWorkedThisWeek = shiftsThisWeek,
                PrefersThisShift = prefers
            });
        }

        return candidates
            .OrderBy(c => c.ShiftsWorkedThisWeek)
            .ThenByDescending(c => c.PrefersThisShift)
            .Take(8)
            .ToList();
    }

    public async Task<ShiftAssignmentDto> ReassignAsync(ReassignDto dto)
    {
        var assignment = await _assignmentRepo.GetByIdAsync(dto.AssignmentId);
        if (assignment == null)
            throw new InvalidOperationException("Assignment not found.");

        var newEmployee = await _employeeRepo.GetByIdAsync(dto.NewEmployeeId);
        if (newEmployee == null)
            throw new InvalidOperationException("Replacement employee not found.");

        assignment.EmployeeId = dto.NewEmployeeId;
        assignment.Status = AssignmentStatus.ManuallyAssigned;
        assignment.Notes = dto.Notes ?? assignment.Notes ?? "Manually reassigned by lead/manager";
        await _assignmentRepo.UpdateAsync(assignment);

        var shift = await _shiftRepo.GetByIdAsync(assignment.ShiftId);

        return new ShiftAssignmentDto
        {
            Id = assignment.Id,
            EmployeeId = assignment.EmployeeId,
            EmployeeName = newEmployee.FullName,
            ShiftId = assignment.ShiftId,
            ShiftName = shift?.Name,
            Date = assignment.Date,
            Status = assignment.Status,
            OriginalEmployeeId = assignment.OriginalEmployeeId,
            Notes = assignment.Notes
        };
    }

    public async Task<ShiftAssignmentDto> AddToShiftAsync(AddToShiftDto dto)
    {
        var employee = await _employeeRepo.GetByIdAsync(dto.EmployeeId);
        if (employee == null) throw new InvalidOperationException("Employee not found.");
        if (!employee.IsActive) throw new InvalidOperationException($"{employee.FullName} is inactive and cannot be scheduled.");

        var shift = await _shiftRepo.GetByIdAsync(dto.ShiftId);
        if (shift == null) throw new InvalidOperationException("Shift not found.");

        // Edge case: a department-owned shift can only take employees from that same department.
        if (shift.DepartmentId.HasValue && shift.DepartmentId.Value != employee.DepartmentId)
            throw new InvalidOperationException($"{employee.FullName} belongs to a different department than this shift.");

        // Edge case: don't add someone who's on approved leave that day.
        var onLeave = await _leaveRepo.GetApprovedLeaveInRangeAsync(dto.Date, dto.Date);
        if (onLeave.Any(l => l.EmployeeId == dto.EmployeeId))
            throw new InvalidOperationException($"{employee.FullName} is on approved leave on {dto.Date:yyyy-MM-dd}.");

        // Edge case: night-shift eligibility still applies even for manual adds.
        bool isNightShift = shift.Name.Equals("Night", StringComparison.OrdinalIgnoreCase);
        if (isNightShift && !employee.IsNightEligible)
            throw new InvalidOperationException($"{employee.FullName} is not eligible for Night shifts. Update their profile first if this is intentional.");

        // Edge case: no double-booking — same employee can't already have an assignment that day.
        var alreadyOnThisShift = await _assignmentRepo.IsEmployeeAssignedOnDateAsync(dto.EmployeeId, dto.Date);
        if (alreadyOnThisShift)
            throw new InvalidOperationException($"{employee.FullName} already has an assignment on {dto.Date:yyyy-MM-dd}.");

        // Intentionally additive — no capacity check. This is the "traffic spike" manual add-on.
        var assignment = new ShiftAssignment
        {
            EmployeeId = dto.EmployeeId,
            ShiftId = dto.ShiftId,
            Date = dto.Date,
            Status = AssignmentStatus.ManuallyAssigned,
            Notes = dto.Notes ?? "Manually added — extra coverage beyond base capacity"
        };
        await _assignmentRepo.AddAsync(assignment);

        return new ShiftAssignmentDto
        {
            Id = assignment.Id,
            EmployeeId = assignment.EmployeeId,
            EmployeeName = employee.FullName,
            ShiftId = assignment.ShiftId,
            ShiftName = shift.Name,
            Date = assignment.Date,
            Status = assignment.Status,
            Notes = assignment.Notes
        };
    }

    public async Task<AddToShiftResultDto> AddMultipleToShiftAsync(AddMultipleToShiftDto dto)
    {
        var result = new AddToShiftResultDto();

        foreach (var employeeId in dto.EmployeeIds.Distinct())
        {
            try
            {
                var added = await AddToShiftAsync(new AddToShiftDto
                {
                    EmployeeId = employeeId,
                    ShiftId = dto.ShiftId,
                    Date = dto.Date,
                    Notes = dto.Notes
                });
                result.Added.Add(added);
            }
            catch (InvalidOperationException ex)
            {
                // Partial success by design: one bad employee (e.g. already booked)
                // shouldn't block the rest of the batch from being added.
                result.Failures.Add($"Employee #{employeeId}: {ex.Message}");
            }
        }

        return result;
    }
}
