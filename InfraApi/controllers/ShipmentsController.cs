using InfraApi.Repositories;
using InfraApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace InfraApi.Controllers;


[ApiController]
[Route("api/[controller]")]
public class ShipmentsController : ControllerBase
{
    private readonly IShipmentRepository _shipments;
    private readonly ILogger<ShipmentsController> _logger;

    public ShipmentsController(IShipmentRepository shipments, ILogger<ShipmentsController> logger)
    {
        _shipments = shipments;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<Shipment>> Create(Shipment shipment)
    {
        try
        {
            if (shipment is null)
                return BadRequest("Request body is required.");
            if (string.IsNullOrWhiteSpace(shipment.TrackingCode))
                return BadRequest("Tracking code required.");
            if (shipment.RouteId <= 0)
                return BadRequest("Route Id must be positive");

            var result = await _shipments.InsertAsync(shipment);
            switch (result)
            {
                case InsertResult.DuplicateKey:
                    _logger.LogWarning("Duplicate tracking code {Code}.", shipment.TrackingCode);
                    return Conflict("Tracking code already in use.");
                case InsertResult.ReferenceNotFound:
                    _logger.LogWarning("Shipment references unknown route {RouteId}.", shipment.RouteId);
                    return UnprocessableEntity("Route not found.");
                case InsertResult.Success:
                    _logger.LogInformation("Created shipment {code}", shipment.TrackingCode);
                    return Created($"/api/shipments/{shipment.TrackingCode}", shipment);
                default:
                    _logger.LogError("Unhandled InsertResult value: {Result}", result);
                    return StatusCode(500, "Internal server error");
            }


        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while creating shipment");
            return StatusCode(500, "internal server error");
        }
    }



    [HttpGet("{trackingCode}")]
    public async Task<ActionResult<Shipment>> GetByTrackingCode(string trackingCode)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(trackingCode))
                return BadRequest("Tracking code required.");
            var shipment = await _shipments.GetByTrackingCodeAsync(trackingCode);
            if (shipment is null)
            {
                _logger.LogWarning("Tracking  {code} not found.", trackingCode);
                return NotFound();
            }
            return Ok(shipment);

        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while getting shipment {code} ", trackingCode);
            return StatusCode(500, "Internal server erron");

        }
    }
    [HttpPatch("{trackingCode}/status")]
    public async Task<ActionResult<Shipment>> UpdateStatus(string TrackingCode,
    [FromBody] StatusUpdateRequest body)

    {
        try
        {
            if (string.IsNullOrWhiteSpace(TrackingCode))
                return BadRequest("Tracking code is required.");
            if (body is null || string.IsNullOrWhiteSpace(body.Status))
                return BadRequest("Status is required.");
            var newStatus = body.Status;

            var allowedFromStatuses = newStatus switch
            {
                "in_transit" => new[] { "pending" },
                "cancelled" => new[] { "pending", "in_transit" },
                "delivered" => new[] { "in_transit" },
                _ => null
            };
            if (allowedFromStatuses is null)
                return UnprocessableEntity($"'{newStatus}' is not valid status .");

            var result = await _shipments.UpdateStatusAsync(TrackingCode, allowedFromStatuses, newStatus);
            switch (result)
            {
                case StatusTransitionResult.NotFound:
                    _logger.LogWarning("Shipment {code} not found ", TrackingCode);
                    return NotFound();
                case StatusTransitionResult.InvalidTransition:
                    _logger.LogWarning("Shipment {code} cannot transitionto {Status} from current state. ", TrackingCode, newStatus);
                    return UnprocessableEntity($"cannot transition to '{newStatus}'from current state");

                case StatusTransitionResult.Success:

                    _logger.LogInformation("shipment {code} updated successful to {Status}", TrackingCode, newStatus);
                    var updated = await _shipments.GetByTrackingCodeAsync(TrackingCode);
                    return Ok(updated);


                default:
                    _logger.LogError("Unhandled StatusTransitionResult value: {Result}", result);
                    return StatusCode(500, "Internal server error");
            }
        }

        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while transitioning shipment {code}", TrackingCode);
            return StatusCode(500, "Internal server error");
        }
    }

}