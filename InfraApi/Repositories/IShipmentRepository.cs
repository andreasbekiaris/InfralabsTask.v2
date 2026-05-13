using InfraApi.Models;
namespace InfraApi.Repositories;

public interface IShipmentRepository
{
    Task<InsertResult> InsertAsync(Shipment shipment);
    Task<Shipment?> GetByTrackingCodeAsync(string trackingCode);
    Task<StatusTransitionResult> UpdateStatusAsync(
        string reference,
        IReadOnlyCollection<string> allowedFromStatuses,
        string newStatus
    );


}