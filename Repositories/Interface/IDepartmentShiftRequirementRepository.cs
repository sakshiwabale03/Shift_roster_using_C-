using ShiftRotationAPI.Models;

namespace ShiftRotationAPI.Repositories.Interfaces;

public interface IDepartmentShiftRequirementRepository : IGenericRepository<DepartmentShiftRequirement>
{
    Task<List<DepartmentShiftRequirement>> GetByDepartmentAsync(int departmentId);
    Task<int?> GetCapacityOverrideAsync(int departmentId, int shiftId);
}
