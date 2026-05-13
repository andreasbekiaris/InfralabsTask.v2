using InfraApi.Models;

namespace InfraApi.Repositories;
public interface IPositionRepository
{
    Task<IReadOnlyList<Position>> GetAllAsync();
    Task<Position?> GetByNameAsync(string name);
    Task<InsertResult> InsertAsync(Position position);
}