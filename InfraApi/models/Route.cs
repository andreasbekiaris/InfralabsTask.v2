namespace InfraApi.Models;
using Route = InfraApi.Models.Route;

public class Route
{
    public int RouteId { get; set; }
    public string RouteName { get; set; } = string.Empty;
    public string OriginName { get; set; } = string.Empty;
    public string DestName { get; set; } = string.Empty;
    public double DistanceKm { get; set; }
    public int ActiveShipmentCount { get; set; }
    public DateTime CreatedAt { get; set; }

}