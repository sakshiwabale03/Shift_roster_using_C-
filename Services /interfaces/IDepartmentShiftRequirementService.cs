using ShiftRotationAPI.DTOs;

namespace ShiftRotationAPI.Services.Interfaces;

public interface IDepartmentShiftRequirementService
{
    Task<List<DepartmentShiftRequirementDto>> GetAllAsync();
    Task<List<DepartmentShiftRequirementDto>> GetByDepartmentAsync(int departmentId);
    Task<DepartmentShiftRequirementDto> CreateAsync(DepartmentShiftRequirementCreateDto dto);
    Task<bool> UpdateAsync(int id, DepartmentShiftRequirementCreateDto dto);
    Task<bool> DeleteAsync(int id);
}
