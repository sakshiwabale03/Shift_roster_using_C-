using System.Text.Json;
using ShiftRotationAPI.DTOs;
using ShiftRotationAPI.Models;
using ShiftRotationAPI.Repositories.Interfaces;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Services.Implementations;

/// <summary>
/// The Rotation Engine.
///
/// Week definition: Sunday -> Saturday.
/// Working-day rule: each employee works at most Policy.MaxWorkingDaysPerWeek
/// days within that Sun-Sat week — the days do NOT need to be consecutive.
/// The engine resets this counter every time it crosses a Sunday.
///
/// Every call also writes one ShiftGenerationRun audit row, and every
/// ShiftAssignment it creates links back to that run — so a run can be
/// inspected, deleted, or regenerated as a single traceable unit.
/// </summary>
public class RotationService : IRotationService
{
    private readonly IEmployeeRepository _employeeRepo;
    private readonly IShiftRepository _shiftRepo;
    private readonly ILeaveRequestRepository _leaveRepo;
    private readonly IShiftPreferenceRepository _preferenceRepo;
    private readonly IShiftAssignmentRepository _assignmentRepo;
    private readonly IHolidayRepository _holidayRepo;
    private readonly ISchedulingPolicyRepository _policyRepo;
    private readonly IDepartmentShiftRequirementRepository _requirementRepo;
    private readonly IShiftGenerationRunRepository _runRepo;

    public RotationService(
        IEmployeeRepository employeeRepo,
        IShiftRepository shiftRepo,
        ILeaveRequestRepository leaveRepo,
        IShiftPreferenceRepository preferenceRepo,
        IShiftAssignmentRepository assignmentRepo,
        IHolidayRepository holidayRepo,
        ISchedulingPolicyRepository policyRepo,
        IDepartmentShiftRequirementRepository requirementRepo,
        IShiftGenerationRunRepository runRepo)
    {
        _employeeRepo = employeeRepo;
        _shiftRepo = shiftRepo;
        _leaveRepo = leaveRepo;
        _preferenceRepo = preferenceRepo;
        _assignmentRepo = assignmentRepo;
        _holidayRepo = holidayRepo;
        _policyRepo = policyRepo;
        _requirementRepo = requirementRepo;
        _runRepo = runRepo;
    }

    public async Task<RotationResultDto> GenerateWeeklyRotationAsync(WeeklyRotationRequestDto request)
    {
        var referenceDate = request.WeekOf ?? DateOnly.FromDateTime(DateTime.UtcNow);

        // Snap to the Sunday of that week. DayOfWeek: Sunday=0 ... Saturday=6
        var sunday = referenceDate.AddDays(-(int)referenceDate.DayOfWeek);
        var saturday = sunday.AddDays(6);

        var result = await GenerateRotationAsync(new RotationRequestDto
        {
            StartDate = sunday,
            EndDate = saturday,
            DepartmentId = request.DepartmentId
        });

        result.WeekStartDate = sunday;
        result.WeekEndDate = saturday;
        return result;
    }

    public async Task<RotationResultDto> GenerateRotationAsync(RotationRequestDto request)
    {
        if (request.EndDate < request.StartDate)
            throw new InvalidOperationException("End date cannot be before start date.");

        var result = new RotationResultDto();
        var policy = await _policyRepo.GetActivePolicyAsync();

        var employees = await _employeeRepo.GetActiveEmployeesAsync(request.DepartmentId);
        var allShifts = (await _shiftRepo.GetAllAsync()).OrderBy(s => s.StartTime).ToList();
        var approvedLeave = await _leaveRepo.GetApprovedLeaveInRangeAsync(request.StartDate, request.EndDate);
        var preferences = await _preferenceRepo.GetAllAsync();
        var requirements = await _requirementRepo.GetAllAsync();

        // Department-owned shifts (DepartmentId set) only apply to their own department.
        // Shared/global shifts (DepartmentId null) apply everywhere. When generating for one
        // specific department, drop any shift that belongs to a different department entirely.
        var shifts = request.DepartmentId.HasValue
            ? allShifts.Where(s => s.DepartmentId == null || s.DepartmentId == request.DepartmentId.Value).ToList()
            : allShifts;

        if (!employees.Any())
        {
            result.Warnings.Add("No active employees found for the given department.");
            return result;
        }
        if (!shifts.Any())
        {
            result.Warnings.Add(request.DepartmentId.HasValue
                ? "No shifts are configured for this department (and no shared shifts exist)."
                : "No shifts are configured in the system.");
            return result;
        }

        // weeklyWorkedDays resets every time the loop crosses a Sunday
        var weeklyWorkedDays = employees.ToDictionary(e => e.Id, _ => 0);
        var assignmentCount = employees.ToDictionary(e => e.Id, _ => 0); // fairness, across the whole run
        var lastShiftEnd = new Dictionary<int, DateTime>();

        var newAssignments = new List<ShiftAssignment>();
        int unfilledSlots = 0;

        for (var date = request.StartDate; date <= request.EndDate; date = date.AddDays(1))
        {
            result.TotalDaysProcessed++;

            // Reset the weekly counter every Sunday (including the very first day if it's not a Sunday,
            // which just means we start mid-week with whatever's already accrued that run).
            if (date.DayOfWeek == DayOfWeek.Sunday && date != request.StartDate)
            {
                foreach (var emp in employees) weeklyWorkedDays[emp.Id] = 0;
            }

            if (await _holidayRepo.IsHolidayAsync(date))
            {
                result.Warnings.Add($"{date:yyyy-MM-dd} skipped (holiday).");
                continue;
            }

            var onLeaveToday = approvedLeave
                .Where(l => l.StartDate.Date <= date.ToDateTime(TimeOnly.MinValue) &&
                            l.EndDate.Date >= date.ToDateTime(TimeOnly.MinValue))
                .Select(l => l.EmployeeId)
                .ToHashSet();

            var assignedToday = new HashSet<int>();

            foreach (var shift in shifts)
            {
                var shiftStartToday = date.ToDateTime(TimeOnly.FromTimeSpan(shift.StartTime));
                bool isNightShift = shift.Name.Equals("Night", StringComparison.OrdinalIgnoreCase);

                // Department-specific capacity override, if one exists; otherwise the shift's own default.
                // Uses the request's department when generating for one department, or the shift's own
                // department when generating for all departments at once (shift.DepartmentId).
                int effectiveCapacity = shift.Capacity;
                var effectiveDeptForOverride = request.DepartmentId ?? shift.DepartmentId;
                if (effectiveDeptForOverride.HasValue)
                {
                    var overrideMatch = requirements.FirstOrDefault(r => r.DepartmentId == effectiveDeptForOverride.Value && r.ShiftId == shift.Id);
                    if (overrideMatch != null) effectiveCapacity = overrideMatch.Capacity;
                }

                var candidates = employees
                    .Where(e => !shift.DepartmentId.HasValue || e.DepartmentId == shift.DepartmentId.Value)  // dept-owned shift -> only that dept's employees
                    .Where(e => !onLeaveToday.Contains(e.Id))
                    .Where(e => !assignedToday.Contains(e.Id))
                    .Where(e => weeklyWorkedDays[e.Id] < policy.MaxWorkingDaysPerWeek)   // weekly 5-day cap (non-consecutive)
                    .Where(e => !isNightShift || e.IsNightEligible)
                    .Where(e => !lastShiftEnd.TryGetValue(e.Id, out var end) ||
                                (shiftStartToday - end).TotalHours >= policy.MinimumRestHours)
                    .ToList();

                var ranked = candidates
                    .OrderBy(e => assignmentCount[e.Id])
                    .ThenBy(e => preferences
                        .Where(p => p.EmployeeId == e.Id && p.ShiftId == shift.Id &&
                                    (p.DayOfWeek == null || p.DayOfWeek == date.DayOfWeek))
                        .Select(p => (int?)p.PreferenceLevel)
                        .DefaultIfEmpty(int.MaxValue)
                        .Min())
                    .ToList();

                var chosen = ranked.Take(effectiveCapacity).ToList();

                // Skill-mix: ensure at least one Expert on the shift if the policy requires it
                if (policy.RequireExpertPerShift && chosen.Count > 0 &&
                    !chosen.Any(e => e.ProficiencyLevel == ProficiencyLevel.Expert))
                {
                    var expertAvailable = ranked.Skip(chosen.Count).FirstOrDefault(e => e.ProficiencyLevel == ProficiencyLevel.Expert);
                    if (expertAvailable != null) chosen[chosen.Count - 1] = expertAvailable;
                    else result.Warnings.Add($"{date:yyyy-MM-dd} — {shift.Name}: no Expert-level employee available for skill-mix rule.");
                }

                // Trainee-pairing avoidance — worst case only, flagged harder on Night
                var traineesChosen = chosen.Where(e => e.ProficiencyLevel == ProficiencyLevel.Trainee).ToList();
                if (traineesChosen.Count > 1)
                {
                    foreach (var trainee in traineesChosen.Skip(1))
                    {
                        var nonTraineeReplacement = ranked.Skip(chosen.Count).FirstOrDefault(e => e.ProficiencyLevel != ProficiencyLevel.Trainee && !chosen.Contains(e));
                        if (nonTraineeReplacement != null) chosen[chosen.IndexOf(trainee)] = nonTraineeReplacement;
                    }
                    if (chosen.Count(e => e.ProficiencyLevel == ProficiencyLevel.Trainee) > 1)
                    {
                        result.Warnings.Add(isNightShift
                            ? $"{date:yyyy-MM-dd} — {shift.Name}: multiple Trainees forced onto NIGHT shift (no non-trainee available) — recommend manager review."
                            : $"{date:yyyy-MM-dd} — {shift.Name}: multiple Trainees paired (no non-trainee available) — acceptable for {shift.Name}, monitor.");
                    }
                }

                foreach (var emp in chosen)
                {
                    newAssignments.Add(new ShiftAssignment { EmployeeId = emp.Id, ShiftId = shift.Id, Date = date });
                    assignedToday.Add(emp.Id);
                    assignmentCount[emp.Id]++;
                    weeklyWorkedDays[emp.Id]++;

                    var shiftEndToday = shiftStartToday.Add(
                        shift.EndTime >= shift.StartTime ? shift.EndTime - shift.StartTime
                                                          : (TimeSpan.FromHours(24) - shift.StartTime + shift.EndTime));
                    lastShiftEnd[emp.Id] = shiftEndToday;
                }

                if (chosen.Count < effectiveCapacity)
                {
                    unfilledSlots += effectiveCapacity - chosen.Count;
                    result.Warnings.Add($"{date:yyyy-MM-dd} — {shift.Name}: only filled {chosen.Count}/{effectiveCapacity} slots.");
                }
            }
        }

        // ---- Persist: create the audit run first, then link every assignment to it ----
        var run = new ShiftGenerationRun
        {
            DepartmentId = request.DepartmentId,
            WeekStartDate = request.StartDate,
            WeekEndDate = request.EndDate,
            GeneratedAt = DateTime.UtcNow,
            AssignmentsCreated = newAssignments.Count,
            UnfilledSlots = unfilledSlots,
            WarningsJson = JsonSerializer.Serialize(result.Warnings),
            Status = GenerationRunStatus.Active
        };
        await _runRepo.AddAsync(run);

        foreach (var assignment in newAssignments)
        {
            assignment.GenerationRunId = run.Id;
            await _assignmentRepo.AddAsync(assignment);
        }

        result.GenerationRunId = run.Id;
        result.TotalAssignmentsCreated = newAssignments.Count;
        result.TotalUnfilledSlots = unfilledSlots;
        result.Assignments = newAssignments.Select(a => new ShiftAssignmentDto
        {
            Id = a.Id,
            EmployeeId = a.EmployeeId,
            EmployeeName = employees.FirstOrDefault(e => e.Id == a.EmployeeId)?.FullName,
            ShiftId = a.ShiftId,
            ShiftName = shifts.FirstOrDefault(s => s.Id == a.ShiftId)?.Name,
            Date = a.Date,
            Status = a.Status
        }).ToList();

        return result;
    }
}
