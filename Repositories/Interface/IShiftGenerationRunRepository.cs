using ShiftRotationAPI.Models;

namespace ShiftRotationAPI.Repositories.Interfaces;

public interface IShiftGenerationRunRepository : IGenericRepository<ShiftGenerationRun>
{
    Task<List<ShiftGenerationRun>> GetRecentAsync(int take = 50);
}
