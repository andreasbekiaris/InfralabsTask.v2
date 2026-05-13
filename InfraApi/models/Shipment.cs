namespace InfraApi.Models;

public class Shipment
{
    public int ShipmentId { get; set; }
    public string TrackingCode { get; set; } = string.Empty;
    public int RouteId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public string RouteName { get; set; } = string.Empty;
    public string OriginName { get; set; } = string.Empty;
    public string DestinationName { get; set; } = string.Empty;
    public double DistanceKm { get; set; }
}
