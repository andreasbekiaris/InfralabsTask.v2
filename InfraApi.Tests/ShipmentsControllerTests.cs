using Xunit;
using Moq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using InfraApi.Controllers;
using InfraApi.Models;
using InfraApi.Repositories;

namespace InfraApi.Tests;

public class ShipmentsControllerTests
{
    private static (ShipmentsController c, Mock<IShipmentRepository> m) Build()
    {
        var mock = new Mock<IShipmentRepository>();
        var ctrl = new ShipmentsController(mock.Object, new Mock<ILogger<ShipmentsController>>().Object);
        return (ctrl, mock);
    }

    // POST /api/shipments

    [Theory]
    [InlineData("", 5)]              // empty tracking code
    [InlineData("SHP-001", 0)]       // invalid route id
    public async Task Create_ReturnsBadRequest_WhenInvalid(string code, int routeId)
    {
        var (ctrl, mock) = Build();

        var result = await ctrl.Create(new Shipment { TrackingCode = code, RouteId = routeId });

        Assert.IsType<BadRequestObjectResult>(result.Result);
        mock.Verify(r => r.InsertAsync(It.IsAny<Shipment>()), Times.Never);
    }

    [Fact]
    public async Task Create_ReturnsConflict_WhenDuplicate()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.InsertAsync(It.IsAny<Shipment>())).ReturnsAsync(InsertResult.DuplicateKey);

        var result = await ctrl.Create(new Shipment { TrackingCode = "SHP-001", RouteId = 5 });

        Assert.IsType<ConflictObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_Returns422_WhenRouteNotFound()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.InsertAsync(It.IsAny<Shipment>())).ReturnsAsync(InsertResult.ReferenceNotFound);

        var result = await ctrl.Create(new Shipment { TrackingCode = "SHP-001", RouteId = 999 });

        Assert.IsType<UnprocessableEntityObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_ReturnsCreated_WhenValid()
    {
         var (ctrl, mock) = Build();
        mock.Setup(r => r.InsertAsync(It.IsAny<Shipment>())).ReturnsAsync(InsertResult.Success);

        var result = await ctrl.Create(new Shipment { TrackingCode = "SHP-001", RouteId = 5 });

        Assert.IsType<CreatedResult>(result.Result);
    }

    // GET /api/shipments/{trackingCode}

    [Fact]
    public async Task GetByTrackingCode_ReturnsNotFound_WhenMissing()
    {
         var (ctrl, mock) = Build();
        mock.Setup(r => r.GetByTrackingCodeAsync("X")).ReturnsAsync((Shipment?)null);

        var result = await ctrl.GetByTrackingCode("X");

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task GetByTrackingCode_ReturnsOk_WhenFound()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.GetByTrackingCodeAsync("SHP-001"))
            .ReturnsAsync(new Shipment { TrackingCode = "SHP-001", Status = "pending" });

        var result = await ctrl.GetByTrackingCode("SHP-001");

        Assert.IsType<OkObjectResult>(result.Result);
    }

    // PATCH /api/shipments/{trackingCode}/status

    [Theory]
    [InlineData("teleported")]   // unknown status
    [InlineData("shipped")]      // typo for in_transit
    public async Task UpdateStatus_Returns422_WhenStatusUnknown(string status)
    {
        var (ctrl, mock) = Build();

        var result = await ctrl.UpdateStatus("SHP-001", new StatusUpdateRequest { Status = status });

        Assert.IsType<UnprocessableEntityObjectResult>(result.Result);

        // Repository never touched — state machine rejected it in the controller.
        mock.Verify(r => r.UpdateStatusAsync(
            It.IsAny<string>(),
            It.IsAny<IReadOnlyCollection<string>>(),
            It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task UpdateStatus_ReturnsNotFound_WhenShipmentMissing()
    {
       var (ctrl, mock) = Build();
        mock.Setup(r => r.UpdateStatusAsync("X", It.IsAny<IReadOnlyCollection<string>>(), "in_transit"))
            .ReturnsAsync(StatusTransitionResult.NotFound);

        var result = await ctrl.UpdateStatus("X", new StatusUpdateRequest { Status = "in_transit" });

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task UpdateStatus_Returns422_WhenTransitionInvalid()
    {
       var (ctrl, mock) = Build();
        mock.Setup(r => r.UpdateStatusAsync("SHP-001", It.IsAny<IReadOnlyCollection<string>>(), "in_transit"))
            .ReturnsAsync(StatusTransitionResult.InvalidTransition);

        var result = await ctrl.UpdateStatus("SHP-001", new StatusUpdateRequest { Status = "in_transit" });

        Assert.IsType<UnprocessableEntityObjectResult>(result.Result);
    }

    [Theory]
    [InlineData("in_transit", "pending")]
    [InlineData("delivered", "in_transit")]
    [InlineData("cancelled", "pending")]
    public async Task UpdateStatus_PassesCorrectFromList(string newStatus, string expectedFrom)
    {
       var (ctrl, mock) = Build();

        IReadOnlyCollection<string>? captured = null;
        mock.Setup(r => r.UpdateStatusAsync("SHP-001", It.IsAny<IReadOnlyCollection<string>>(), newStatus))
            .Callback<string, IReadOnlyCollection<string>, string>((_, from, _) => captured = from)
            .ReturnsAsync(StatusTransitionResult.Success);

        mock.Setup(r => r.GetByTrackingCodeAsync("SHP-001"))
            .ReturnsAsync(new Shipment { TrackingCode = "SHP-001", Status = newStatus });

        await ctrl.UpdateStatus("SHP-001", new StatusUpdateRequest { Status = newStatus });

        Assert.Contains(expectedFrom, captured!);
    }

    [Fact]
    public async Task UpdateStatus_ReturnsOk_WhenSuccess()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.UpdateStatusAsync("SHP-001", It.IsAny<IReadOnlyCollection<string>>(), "in_transit"))
            .ReturnsAsync(StatusTransitionResult.Success);
        mock.Setup(r => r.GetByTrackingCodeAsync("SHP-001"))
            .ReturnsAsync(new Shipment { TrackingCode = "SHP-001", Status = "in_transit" });

        var result = await ctrl.UpdateStatus("SHP-001", new StatusUpdateRequest { Status = "in_transit" });

        Assert.IsType<OkObjectResult>(result.Result);
    }
}