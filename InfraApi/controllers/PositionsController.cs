using Microsoft.AspNetCore.Mvc;
using InfraApi.Models;
using System.Linq;
using InfraApi.Repositories;
using Microsoft.Extensions.Logging;
using InfraApi.utils;
namespace InfraApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PositionsController : ControllerBase
{
    // Logger so we can see what happens in the API
    private readonly ILogger<PositionsController> _logger;
    private readonly IPositionRepository _positions;
    public PositionsController(IPositionRepository positions, ILogger<PositionsController> logger)
    {
        _positions = positions;
        _logger = logger;
    }

    // GET /api/positions
    // Returns all positions stored in the database
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Position>>> GetAll()
    {
        try
        {

            var positions = await _positions.GetAllAsync();

            _logger.LogInformation("returned {count} positions", positions.Count);
            return Ok(positions);
        }
        catch (Exception ex)
        {
            // If something goes wrong (DB connection etc)
            _logger.LogError(ex, "Error while getting positions.");
            return StatusCode(500, "Internal server error");
        }
    }

    // POST /api/positions

    [HttpPost]
    public async Task<ActionResult<Position>> Create(Position position)
    {
        try
        {
            // Check if body is empty
            if (position is null)
            {
                return BadRequest("Request body is required.");
            }

            // Check that name exists
            if (string.IsNullOrWhiteSpace(position.Name))
            {
                return BadRequest("Name is required.");
            }

            // Validate coordinates
            if (position.Lat < -90 || position.Lat > 90 || position.Lon < -180 || position.Lon > 180)
            {
                return BadRequest("Longitude must be between -180 and 180 and Latitude must be between -90 and 90.");
            }
            var result = await _positions.InsertAsync(position);
            if (result == InsertResult.DuplicateKey)
            {
                _logger.LogWarning("Attempted to insert duplicate position {Name}", position.Name);
                return Conflict("A position with that name already exists.");
            }
            _logger.LogInformation("Inserted position {Name}", position.Name);
            return Created($"/api/positions/{position.Name}", position);
        }

        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while inserting position.");

            return StatusCode(500, "Internal server error");
        }
    }

    // GET /api/positions/{name}/distance
    // Calculates distance from this position to all the others
    [HttpGet("{name}/distance")]
    public async Task<ActionResult<IReadOnlyList<Distance>>> GetDistances(string name)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return BadRequest("Name is required.");
            }
            var origin = await _positions.GetByNameAsync(name);
            if (origin is null)
            {
                _logger.LogWarning("position {name} not found.", name);
                return NotFound();
            }
            var positions = await _positions.GetAllAsync();
            var results = positions
            .Where(p => p.Name != origin.Name)
               .Select(p => new Distance
               {
                   Name = p.Name,
                   Distancekm = DistanceCalculator.CalculateDistance(origin.Lat, origin.Lon, p.Lat, p.Lon)
               });


            _logger.LogInformation("Calculated distances from {Name}.", name);
            return Ok(results);
        }

        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while calculating distances from {Name}.", name);
            return StatusCode(500, "Internal server error");
        }
    }
}