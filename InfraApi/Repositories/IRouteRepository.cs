using InfraApi.Models;

using Route = InfraApi.Models.Route;
namespace InfraApi.Repositories;

public interface IRouteRepository
{
    Task<IReadOnlyList<Route>> GetAllAsync();

    Task<Route?> GetByNameAsync(string name);
    Task<InsertResult> InsertAsync(Route route);


}