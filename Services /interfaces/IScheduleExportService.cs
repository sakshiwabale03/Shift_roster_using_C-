namespace ShiftRotationAPI.Services.Interfaces;

public interface IScheduleExportService
{
    /// <summary>Builds an .xlsx workbook for a date range and returns the raw file bytes.</summary>
    Task<byte[]> ExportScheduleAsync(DateOnly start, DateOnly end, int? departmentId);
}
