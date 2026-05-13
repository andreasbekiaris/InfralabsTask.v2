using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using InfraApi.utils;
using InfraApi.Options;
using InfraApi.Models;
using System.Security.AccessControl;
namespace InfraApi.Repositories;



public class SqlShipmentRepository : IShipmentRepository
{
    private readonly string _connectionString;

    public SqlShipmentRepository(IOptions<ConnectionStringOptions> options)
    {
        _connectionString = options.Value.DefaultConnection;
    }
    public async Task<Shipment?> GetByTrackingCodeAsync(string trackingcode)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"SELECT s.shipment_id, s.tracking_code, s.route_id, s.status, s.created_at, s.updated_at,
       r.route_name, r.origin_name, r.dest_name,
       o.pos_lat AS origin_lat, o.pos_lon AS origin_lon,
       d.pos_lat AS dest_lat,   d.pos_lon AS dest_lon
FROM shipments s
JOIN routes r ON s.route_id = r.route_id
JOIN positions o ON r.origin_name = o.pos_name
JOIN positions d ON r.dest_name = d.pos_name
WHERE s.tracking_code = @code";

        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@code", SqlDbType.NVarChar, 32).Value = trackingcode;
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;

        var originLat = reader.GetDouble(reader.GetOrdinal("origin_lat"));
        var originLon = reader.GetDouble(reader.GetOrdinal("origin_lon"));
        var destLat = reader.GetDouble(reader.GetOrdinal("dest_lat"));
        var destLon = reader.GetDouble(reader.GetOrdinal("dest_lon"));
        return new Shipment
        {
            ShipmentId = reader.GetInt32(reader.GetOrdinal("shipment_id")),
            TrackingCode = reader.GetString(reader.GetOrdinal("tracking_code")),
            Status = reader.GetString(reader.GetOrdinal("status")),
            RouteName = reader.GetString(reader.GetOrdinal("route_name")),
            OriginName = reader.GetString(reader.GetOrdinal("origin_name")),
            DestinationName = reader.GetString(reader.GetOrdinal("dest_name")),
            DistanceKm = DistanceCalculator.CalculateDistance(originLat, originLon, destLat, destLon),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at")),
            UpdatedAt = reader.GetDateTime(reader.GetOrdinal("updated_at"))
        };
    }
    public async Task<InsertResult> InsertAsync(Shipment shipment)
    {


        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"INSERT INTO shipments (tracking_code,route_id,status)
        VALUES (@code,@RouteId,'pending')";

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@code", SqlDbType.NVarChar, 32).Value = shipment.TrackingCode;
        cmd.Parameters.Add("@RouteId", SqlDbType.Int).Value = shipment.RouteId;
        try
        {
            await cmd.ExecuteNonQueryAsync();
            return InsertResult.Success;
        }
        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
        {

            return InsertResult.DuplicateKey;
        }
        catch (SqlException ex) when (ex.Number == 547)
        {

            return InsertResult.ReferenceNotFound;
        }
    }


    public async Task<StatusTransitionResult> UpdateStatusAsync(string trackingCode,
            IReadOnlyCollection<string> allowedFromStatuses, string newStatus)
    {

        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        var paramNames = new List<string>();
        await using var cmd = new SqlCommand();
        cmd.Connection = conn;
        int i = 0;
        foreach (var fromStatus in allowedFromStatuses)
        {
            var paramName = $"@From{i}";
            paramNames.Add(paramName);
            cmd.Parameters.Add(paramName, SqlDbType.NVarChar, 16).Value = fromStatus;
            i++;
        }
        var inclause = string.Join(",", paramNames);
        cmd.CommandText = $@"UPDATE shipments SET status = @NewStatus, updated_at = GETUTCDATE()
            WHERE tracking_code = @Code
            AND status IN ({inclause})";
        cmd.Parameters.Add("@NewStatus", SqlDbType.NVarChar, 16).Value = newStatus;
        cmd.Parameters.Add("@Code", SqlDbType.NVarChar, 32).Value = trackingCode;
        var rowsAffected = await cmd.ExecuteNonQueryAsync();

        if (rowsAffected == 1)
        {
            return StatusTransitionResult.Success;
        }

        await using var checkCmd = new SqlCommand("SELECT COUNT(*) FROM shipments WHERE tracking_code = @code", conn);
        checkCmd.Parameters.Add("@code", SqlDbType.NVarChar, 32).Value = trackingCode;

        var count = (int)(await checkCmd.ExecuteScalarAsync() ?? 0);

        if (count == 0)
            return StatusTransitionResult.NotFound;
        else
            return StatusTransitionResult.InvalidTransition;





    }
}
