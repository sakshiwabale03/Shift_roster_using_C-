using ShiftRotationAPI.DTOs;
using ShiftRotationAPI.Models;
using ShiftRotationAPI.Repositories.Interfaces;
using ShiftRotationAPI.Services.Interfaces;

namespace ShiftRotationAPI.Services.Implementations;

public class DepartmentShiftRequirementService : IDepartmentShiftRequirementService
{
    private readonly IDepartmentShiftRequirementRepository _repo;
    public DepartmentShiftRequirementService(IDepartmentShiftRequirementRepository repo) => _repo = repo;

    public async Task<List<DepartmentShiftRequirementDto>> GetAllAsync()
    {
        var items = await _repo.GetAllAsync();
        return items.Select(ToDto).ToList();
    }

    public async Task<List<DepartmentShiftRequirementDto>> GetByDepartmentAsync(int departmentId)
    {
        var items = await _repo.GetByDepartmentAsync(departmentId);
        return items.Select(ToDto).ToList();
    }

    public async Task<DepartmentShiftRequirementDto> CreateAsync(DepartmentShiftRequirementCreateDto dto)
    {
        var entity = new DepartmentShiftRequirement
        {
            DepartmentId = dto.DepartmentId,
            ShiftId = dto.ShiftId,
            Capacity = dto.Capacity
        };
        await _repo.AddAsync(entity);
        return ToDto(entity);
    }

    public async Task<bool> UpdateAsync(int id, DepartmentShiftRequirementCreateDto dto)
    {
        var entity = await _repo.GetByIdAsync(id);
        if (entity == null) return false;
        entity.DepartmentId = dto.DepartmentId;
        entity.ShiftId = dto.ShiftId;
        entity.Capacity = dto.Capacity;
        await _repo.UpdateAsync(entity);
        return true;
    }

    public Task<bool> DeleteAsync(int id) => _repo.DeleteAsync(id);

    private static DepartmentShiftRequirementDto ToDto(DepartmentShiftRequirement r) => new()
    {
        Id = r.Id,
        DepartmentId = r.DepartmentId,
        DepartmentName = r.Department?.Name,
        ShiftId = r.ShiftId,
        ShiftName = r.Shift?.Name,
        Capacity = r.Capacity
    };
}
