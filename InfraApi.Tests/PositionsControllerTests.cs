using Xunit;
using Moq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using InfraApi.Controllers;
using InfraApi.Models;
using InfraApi.Repositories;
using InfraApi.utils;
namespace InfraApi.Tests;

public class PositionsControllerTests
{

    private static (PositionsController controller, Mock<IPositionRepository> mock) Build()
    {
        var mock = new Mock<IPositionRepository>();
        var logger = new Mock<ILogger<PositionsController>>();
        var controller = new PositionsController(mock.Object, logger.Object);
        return (controller, mock);
    }



    [Fact]
    public async Task GetAll_ReturnsOk_WithAllPositions()
    {
        var (controller, mock) = Build();

        mock.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Position>
            {
                new Position { Name = "Athens", Lat = 37.98, Lon = 23.72 },
                new Position { Name = "London", Lat = 51.50, Lon = -0.12 }
            });

        var result = await controller.GetAll();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var positions = Assert.IsAssignableFrom<IReadOnlyList<Position>>(ok.Value);
        Assert.Equal(2, positions.Count);
    }

    [Fact]
    public async Task GetAll_ReturnsOk_WithEmptyList_WhenNoPositionsExist()
    {
        var (controller, mock) = Build();

        
        mock.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Position>());

        var result = await controller.GetAll();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var positions = Assert.IsAssignableFrom<IReadOnlyList<Position>>(ok.Value);
        Assert.Empty(positions);
    }

    [Fact]
    public async Task GetAll_Returns500_WhenRepositoryThrows()
    {
        var (controller, mock) = Build();

        mock.Setup(r => r.GetAllAsync())
            .ThrowsAsync(new Exception("Connection lost"));

        var result = await controller.GetAll();

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
    }



    [Theory]
    [InlineData("")]       // empty string
    [InlineData("   ")]    // whitespace only
    [InlineData(null)]     // null
    public async Task Create_ReturnsBadRequest_WhenNameIsInvalid(string? name)
    {
        var (controller, mock) = Build();

        var result = await controller.Create(new Position { Name = name, Lat = 37.98, Lon = 23.72 });

        Assert.IsType<BadRequestObjectResult>(result.Result);


        mock.Verify(r => r.InsertAsync(It.IsAny<Position>()), Times.Never);
    }


    // lat: valid range -90 to 90. lon: valid range -180 to 180.
    [Theory]
    [InlineData(95, 23.72)]   // lat  high
    [InlineData(-95, 23.72)]   // lat  low
    [InlineData(37.98, 200)]     // lon  high
    [InlineData(37.98, -200)]    // lon low
    public async Task Create_ReturnsBadRequest_WhenCoordinatesAreOutOfRange(double lat, double lon)
    {
        var (controller, mock) = Build();

        var result = await controller.Create(new Position { Name = "Athens", Lat = lat, Lon = lon });

        Assert.IsType<BadRequestObjectResult>(result.Result);
        mock.Verify(r => r.InsertAsync(It.IsAny<Position>()), Times.Never);
    }

    [Fact]
    public async Task Create_ReturnsConflict_WhenNameAlreadyExists()
    {
        var (controller, mock) = Build();

        mock.Setup(r => r.InsertAsync(It.IsAny<Position>()))
            .ReturnsAsync(InsertResult.DuplicateKey);

        var result = await controller.Create(new Position { Name = "Athens", Lat = 37.98, Lon = 23.72 });

        Assert.IsType<ConflictObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_ReturnsCreated_WhenPositionIsValid()
    {
        var (controller, mock) = Build();

        mock.Setup(r => r.InsertAsync(It.IsAny<Position>()))
            .ReturnsAsync(InsertResult.Success);

        var result = await controller.Create(new Position { Name = "Athens", Lat = 37.98, Lon = 23.72 });

        Assert.IsType<CreatedResult>(result.Result);
    }

    [Fact]
    public async Task Create_Returns500_WhenRepositoryThrows()
    {
        var (controller, mock) = Build();

        mock.Setup(r => r.InsertAsync(It.IsAny<Position>()))
            .ThrowsAsync(new Exception("Unexpected DB error"));

        var result = await controller.Create(new Position { Name = "Athens", Lat = 37.98, Lon = 23.72 });

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
    }



    [Fact]
    public async Task GetDistances_ReturnsNotFound_WhenOriginDoesNotExist()
    {
        var (controller, mock) = Build();

        
        mock.Setup(r => r.GetByNameAsync("Athens"))
            .ReturnsAsync((Position?)null);

        var result = await controller.GetDistances("Athens");

        Assert.IsType<NotFoundResult>(result.Result);

        mock.Verify(r => r.GetAllAsync(), Times.Never);
    }

    [Fact]
    public async Task GetDistances_ReturnsOk_WithCorrectDistances_ForRealCoordinates()
    {
        var (controller, mock) = Build();

        var athens = new Position { Name = "Athens", Lat = 37.98, Lon = 23.72 };
        var london = new Position { Name = "London", Lat = 51.50, Lon = -0.12 };
        var berlin = new Position { Name = "Berlin", Lat = 52.52, Lon = 13.40 };

        mock.Setup(r => r.GetByNameAsync("Athens")).ReturnsAsync(athens);

        
        mock.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Position> { athens, london, berlin });

        var result = await controller.GetDistances("Athens");

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var distances = Assert.IsAssignableFrom<IEnumerable<Distance>>(ok.Value).ToList();

        
        Assert.DoesNotContain(distances, d => d.Name == "Athens");
        Assert.Equal(2, distances.Count);

       
        var toLondon = distances.Single(d => d.Name == "London");
        Assert.InRange(toLondon.Distancekm, 2380, 2410);

        // Athens → Berlin ≈ 1803 km.
        var toBerlin = distances.Single(d => d.Name == "Berlin");
        Assert.InRange(toBerlin.Distancekm, 1788, 1818);
    }

    [Fact]
    public async Task GetDistances_ReturnsOk_WithEmptyList_WhenNoOtherPositionsExist()
    {
        var (controller, mock) = Build();

        var athens = new Position { Name = "Athens", Lat = 37.98, Lon = 23.72 };

        mock.Setup(r => r.GetByNameAsync("Athens")).ReturnsAsync(athens);

        
        mock.Setup(r => r.GetAllAsync())
            .ReturnsAsync(new List<Position> { athens });

        var result = await controller.GetDistances("Athens");

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var distances = Assert.IsAssignableFrom<IEnumerable<Distance>>(ok.Value).ToList();
        Assert.Empty(distances);
    }

    [Fact]
    public async Task GetDistances_Returns500_WhenRepositoryThrows()
    {
        var (controller, mock) = Build();

        mock.Setup(r => r.GetByNameAsync(It.IsAny<string>()))
            .ThrowsAsync(new Exception("DB error"));

        var result = await controller.GetDistances("Athens");

        var status = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, status.StatusCode);
    }
}