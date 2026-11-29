using Microsoft.EntityFrameworkCore;
using ShiftRotationAPI.Data;
using ShiftRotationAPI.Models;
using ShiftRotationAPI.Repositories.Interfaces;

namespace ShiftRotationAPI.Repositories.Implementations;

public class ShiftGenerationRunRepository : GenericRepository<ShiftGenerationRun>, IShiftGenerationRunRepository
{
    public ShiftGenerationRunRepository(AppDbContext context) : base(context) { }

    public override async Task<List<ShiftGenerationRun>> GetAllAsync() =>
        await _dbSet.Include(r => r.Department).OrderByDescending(r => r.GeneratedAt).AsNoTracking().ToListAsync();

    public async Task<List<ShiftGenerationRun>> GetRecentAsync(int take = 50) =>
        await _dbSet.Include(r => r.Department).OrderByDescending(r => r.GeneratedAt).Take(take).AsNoTracking().ToListAsync();
}
