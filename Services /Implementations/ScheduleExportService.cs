using ClosedXML.Excel;
using ShiftRotationAPI.Models;
using ShiftRotationAPI.Repositories.Interfaces;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Services.Implementations;

public class ScheduleExportService : IScheduleExportService
{
    private readonly IShiftAssignmentRepository _assignmentRepo;
    private readonly IShiftRepository _shiftRepo;
    private readonly IDepartmentRepository _departmentRepo;

    public ScheduleExportService(
        IShiftAssignmentRepository assignmentRepo,
        IShiftRepository shiftRepo,
        IDepartmentRepository departmentRepo)
    {
        _assignmentRepo = assignmentRepo;
        _shiftRepo = shiftRepo;
        _departmentRepo = departmentRepo;
    }

    public async Task<byte[]> ExportScheduleAsync(DateOnly start, DateOnly end, int? departmentId)
    {
        var assignments = await _assignmentRepo.GetByDateRangeAsync(start, end, departmentId);
        var shifts = (await _shiftRepo.GetAllAsync()).OrderBy(s => s.StartTime).ToList();
        var departments = await _departmentRepo.GetAllAsync();

        using var workbook = new XLWorkbook();

        // ---- Sheet 1: Grid view (Shift rows x Date columns) — mirrors the ops console UI ----
        var gridSheet = workbook.Worksheets.Add("Weekly Grid");
        gridSheet.Cell(1, 1).Value = "Shift";
        gridSheet.Cell(1, 1).Style.Font.Bold = true;

        var days = new List<DateOnly>();
        for (var d = start; d <= end; d = d.AddDays(1)) days.Add(d);

        for (int col = 0; col < days.Count; col++)
        {
            var cell = gridSheet.Cell(1, col + 2);
            cell.Value = $"{days[col]:ddd MM/dd}";
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B2540");
            cell.Style.Font.FontColor = XLColor.White;
        }
        gridSheet.Cell(1, 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#1B2540");
        gridSheet.Cell(1, 1).Style.Font.FontColor = XLColor.White;

        int row = 2;
        foreach (var shift in shifts)
        {
            gridSheet.Cell(row, 1).Value = shift.Name;
            gridSheet.Cell(row, 1).Style.Font.Bold = true;

            for (int col = 0; col < days.Count; col++)
            {
                var dayMatches = assignments.Where(a => a.ShiftId == shift.Id && a.Date == days[col]).ToList();
                var lines = dayMatches.Select(a =>
                {
                    var label = a.Employee?.FullName ?? (a.Status == AssignmentStatus.Vacant ? "VACANT" : "Unassigned");
                    var tag = a.Status switch
                    {
                        AssignmentStatus.Vacant => " [VACANT]",
                        AssignmentStatus.CoveredByManager => " [MANAGER COVERING]",
                        AssignmentStatus.ManuallyAssigned => " [MANUAL]",
                        _ => ""
                    };
                    return label + tag;
                });
                var cellValue = string.Join("\n", lines);
                var cell = gridSheet.Cell(row, col + 2);
                cell.Value = cellValue;
                cell.Style.Alignment.WrapText = true;
                if (dayMatches.Any(a => a.Status == AssignmentStatus.Vacant))
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#FDECEA");
                else if (dayMatches.Any(a => a.Status == AssignmentStatus.CoveredByManager))
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#F1E8FB");
            }
            row++;
        }
        gridSheet.Columns().AdjustToContents();
        gridSheet.Column(1).Width = 14;

        // ---- Sheet 2: Flat assignment list — good for filtering/pivoting in Excel ----
        var flatSheet = workbook.Worksheets.Add("Assignments");
        string[] headers = { "Date", "Day", "Shift", "Employee", "Department", "Proficiency", "Status", "Notes" };
        for (int c = 0; c < headers.Length; c++)
        {
            var cell = flatSheet.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B2540");
            cell.Style.Font.FontColor = XLColor.White;
        }

        int r = 2;
        foreach (var a in assignments.OrderBy(a => a.Date).ThenBy(a => a.ShiftId))
        {
            var deptName = a.Employee != null ? departments.FirstOrDefault(d => d.Id == a.Employee.DepartmentId)?.Name : null;
            flatSheet.Cell(r, 1).Value = a.Date.ToString("yyyy-MM-dd");
            flatSheet.Cell(r, 2).Value = a.Date.DayOfWeek.ToString();
            flatSheet.Cell(r, 3).Value = a.Shift?.Name ?? "";
            flatSheet.Cell(r, 4).Value = a.Employee?.FullName ?? (a.Status == AssignmentStatus.Vacant ? "VACANT" : "");
            flatSheet.Cell(r, 5).Value = deptName ?? "";
            flatSheet.Cell(r, 6).Value = a.Employee?.ProficiencyLevel.ToString() ?? "";
            flatSheet.Cell(r, 7).Value = a.Status.ToString();
            flatSheet.Cell(r, 8).Value = a.Notes ?? "";
            r++;
        }
        flatSheet.Columns().AdjustToContents();
        flatSheet.SheetView.FreezeRows(1);
        gridSheet.SheetView.FreezeRows(1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
