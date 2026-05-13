using Xunit;
using Moq;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using InfraApi.Controllers;
using InfraApi.Models;
using InfraApi.Repositories;

namespace InfraApi.Tests;

public class RoutesControllerTests
{
    private static (RoutesController ctrl, Mock<IRouteRepository> mock) Build()
    {
        var mock = new Mock<IRouteRepository>();
        var ctrl = new RoutesController(mock.Object, new Mock<ILogger<RoutesController>>().Object);
        return (ctrl, mock);
    }

    // GET /api/routes

    [Fact]
    public async Task GetAll_ReturnsOk_WithRoutes()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Route>
        {
            new() { RouteName = "Athens-London", OriginName = "Athens", DestName = "London" }
        });

        var result = await ctrl.GetAll();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<Route>>(ok.Value));
    }

    [Fact]
    public async Task GetAll_Returns500_WhenRepositoryThrows()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.GetAllAsync()).ThrowsAsync(new Exception());

        var result = await ctrl.GetAll();

        Assert.Equal(500, Assert.IsType<ObjectResult>(result.Result).StatusCode);
    }

    // GET /api/routes/{routeName}

    [Fact]
    public async Task GetByName_ReturnsNotFound_WhenMissing()
    {
       var (ctrl, mock) = Build();
        mock.Setup(r => r.GetByNameAsync("X")).ReturnsAsync((Route?)null);

        var result = await ctrl.GetByName("X");

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task GetByName_ReturnsOk_WhenFound()
    {
         var (ctrl, mock) = Build();
        mock.Setup(r => r.GetByNameAsync("Athens-London"))
            .ReturnsAsync(new Route { RouteName = "Athens-London" });

        var result = await ctrl.GetByName("Athens-London");

        Assert.IsType<OkObjectResult>(result.Result);
    }

    // POST /api/routes

    [Theory]
    [InlineData("", "Athens", "London")]      // empty name
    [InlineData("R1", "", "London")]          // empty origin
    [InlineData("R1", "Athens", "")]          // empty dest
    [InlineData("R1", "Same", "Same")]        // origin == dest
    public async Task Create_ReturnsBadRequest_WhenInvalid(string name, string origin, string dest)
    {
        var (ctrl, mock) = Build();

        var result = await ctrl.Create(new Route { RouteName = name, OriginName = origin, DestName = dest });

        Assert.IsType<BadRequestObjectResult>(result.Result);
        mock.Verify(r => r.InsertAsync(It.IsAny<Route>()), Times.Never);
    }

    [Fact]
    public async Task Create_ReturnsConflict_WhenDuplicate()
    {
       var (ctrl, mock) = Build();
        mock.Setup(r => r.InsertAsync(It.IsAny<Route>())).ReturnsAsync(InsertResult.DuplicateKey);

        var result = await ctrl.Create(new Route { RouteName = "R1", OriginName = "A", DestName = "B" });

        Assert.IsType<ConflictObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_Returns422_WhenOriginOrDestNotFound()
    {
       var (ctrl, mock) = Build();
        mock.Setup(r => r.InsertAsync(It.IsAny<Route>())).ReturnsAsync(InsertResult.ReferenceNotFound);

        var result = await ctrl.Create(new Route { RouteName = "R1", OriginName = "A", DestName = "B" });

        Assert.IsType<UnprocessableEntityObjectResult>(result.Result);
    }

    [Fact]
    public async Task Create_ReturnsCreated_WhenValid()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.InsertAsync(It.IsAny<Route>())).ReturnsAsync(InsertResult.Success);

        var result = await ctrl.Create(new Route { RouteName = "R1", OriginName = "A", DestName = "B" });

        Assert.IsType<CreatedResult>(result.Result);
    }

    [Fact]
    public async Task Create_Returns500_WhenRepositoryThrows()
    {
        var (ctrl, mock) = Build();
        mock.Setup(r => r.InsertAsync(It.IsAny<Route>())).ThrowsAsync(new Exception());

        var result = await ctrl.Create(new Route { RouteName = "R1", OriginName = "A", DestName = "B" });

        Assert.Equal(500, Assert.IsType<ObjectResult>(result.Result).StatusCode);
    }
}