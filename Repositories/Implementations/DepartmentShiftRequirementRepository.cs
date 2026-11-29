using Microsoft.EntityFrameworkCore;
using ShiftRotationAPI.Data;
using ShiftRotationAPI.Models;
using ShiftRotationAPI.Repositories.Interfaces;

namespace ShiftRotationAPI.Repositories.Implementations;

public class DepartmentShiftRequirementRepository : GenericRepository<DepartmentShiftRequirement>, IDepartmentShiftRequirementRepository
{
    public DepartmentShiftRequirementRepository(AppDbContext context) : base(context) { }

    public override async Task<List<DepartmentShiftRequirement>> GetAllAsync() =>
        await _dbSet.Include(r => r.Department).Include(r => r.Shift).AsNoTracking().ToListAsync();

    public async Task<List<DepartmentShiftRequirement>> GetByDepartmentAsync(int departmentId) =>
        await _dbSet.Include(r => r.Shift).Where(r => r.DepartmentId == departmentId).AsNoTracking().ToListAsync();

    public async Task<int?> GetCapacityOverrideAsync(int departmentId, int shiftId)
    {
        var match = await _dbSet.FirstOrDefaultAsync(r => r.DepartmentId == departmentId && r.ShiftId == shiftId);
        return match?.Capacity;
    }
}
