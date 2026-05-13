using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using InfraApi.Models;
using InfraApi.Repositories;
using Route = InfraApi.Models.Route;


namespace InfraApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RoutesController : ControllerBase
{
    private readonly IRouteRepository _routes;
    private readonly ILogger<RoutesController> _logger;

    public RoutesController(IRouteRepository route, ILogger<RoutesController> logger)
    {
        _routes = route;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Route>>> GetAll()
    {
        try
        {
            var routes = await _routes.GetAllAsync();
            _logger.LogInformation("Retrieved {Count} routes", routes.Count);
            return Ok(routes);

        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while getting route");
            return StatusCode(500, "Internal server error");
        }



    }

    [HttpGet("{routename}")]
    public async Task<ActionResult<Route>> GetByName(string routename)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(routename))
            {
                return BadRequest("Route name is required");
            }
            var route = await _routes.GetByNameAsync(routename);
            if (route is null)
            {
                _logger.LogWarning("Route {RouteNumber} not found", routename);
                return NotFound();
            }
            return Ok(route);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while getting route {routename}.", routename);
            return StatusCode(500, "Internal server error");
        }
    }
    [HttpPost]
    public async Task<ActionResult<Route>> Create(Route route)
    {
        try
        {
            if (route is null)
                return BadRequest("Request body is required.");

            if (string.IsNullOrWhiteSpace(route.RouteName))
                return BadRequest("Route name is required.");

            if (string.IsNullOrWhiteSpace(route.OriginName))
                return BadRequest("Origin route is required.");

            if (string.IsNullOrWhiteSpace(route.DestName))
                return BadRequest("Destination  is required.");
            if (route.OriginName == route.DestName)
            {
                return BadRequest("Origin and destination must differ");
            }
            var result = await _routes.InsertAsync(route);
            switch (result)
            {
                case InsertResult.DuplicateKey:
                    _logger.LogWarning("Duplicate route name {RouteName}.", route.RouteName);
                    return Conflict("Route Name already in use.");

                case InsertResult.ReferenceNotFound:
                    _logger.LogWarning("Route {RouteName} references unknown destination.", route.RouteName);
                    return UnprocessableEntity("Origin or destination  not found.");

                case InsertResult.Success:
                    _logger.LogInformation("Inserted route {RouteName}.", route.RouteName);
                    return Created($"/api/routes/{route.RouteName}", route);

                default:

                    _logger.LogError("Unhandled InsertResult value: {Result}", result);
                    return StatusCode(500, "Internal server error");

            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while inserting route");
            return StatusCode(500, "Internal server error");
        }
    }




}