using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using InfraApi.utils;
using InfraApi.Options;
using Route = InfraApi.Models.Route;
namespace InfraApi.Repositories;

public class SqlRouteRepository : IRouteRepository
{
    private readonly string _connectionString;


    public SqlRouteRepository(IOptions<ConnectionStringOptions> options)
    {
        _connectionString = options.Value.DefaultConnection;
    }

    public async Task<IReadOnlyList<Route>> GetAllAsync()
    {
        var routes = new List<Route>();
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"SELECT r.route_id,r.route_name,r.origin_name,dest_name,r.created_at, o.pos_lat AS origin_lat ,o.pos_lon AS origin_lon , d.pos_lat  AS dest_lat , d.pos_lon AS dest_lon 
        ,(SELECT COUNT(*) FROM shipments s WHERE s.status IN ('pending','in_transit') AND s.route_id = r.route_id)AS active_shipment_count
     FROM routes r  
     JOIN positions o ON o.pos_name = r.origin_name 
     JOIN positions d ON d.pos_name = r.dest_name 
     ORDER BY r.route_name  ";


        await using var cmd = new SqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var originlat = reader.GetDouble(reader.GetOrdinal("origin_lat"));
            var originlon = reader.GetDouble(reader.GetOrdinal("origin_lon"));
            var destlat = reader.GetDouble(reader.GetOrdinal("dest_lat"));
            var destlon = reader.GetDouble(reader.GetOrdinal("dest_lon"));


            var distance = DistanceCalculator.CalculateDistance(originlat, originlon, destlat, destlon);
            routes.Add(new Route
            {
                RouteId = reader.GetInt32(reader.GetOrdinal("route_id")),
                RouteName = reader.GetString(reader.GetOrdinal("route_name")),
                OriginName = reader.GetString(reader.GetOrdinal("origin_name")),
                DestName = reader.GetString(reader.GetOrdinal("dest_name")),
                CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at")),
                DistanceKm = distance,
                ActiveShipmentCount = reader.GetInt32(reader.GetOrdinal("active_shipment_count"))



            });
        }

        return routes;


    }
    public async Task<Route?> GetByNameAsync(string RouteName)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        const string sql = @"SELECT r.route_name , r.route_id ,r.origin_name,r.dest_name ,r.created_at ,o.pos_lat AS origin_lat ,o.pos_lon AS origin_lon , d.pos_lat AS dest_lat , d.pos_lon AS dest_lon,
        (SELECT COUNT (*) FROM shipments s  WHERE s.route_id = r.route_id AND s.status IN ('pending','in_transit') ) AS active_shipment_count FROM routes r 
        JOIN  positions o ON r.origin_name = o.pos_name 
        JOIN   positions d ON d.pos_name = r.dest_name WHERE r.route_name = @RouteName";


        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@RouteName", SqlDbType.NVarChar, 128).Value = RouteName;

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        var originlat = reader.GetDouble(reader.GetOrdinal("origin_lat"));
        var originlon = reader.GetDouble(reader.GetOrdinal("origin_lon"));
        var destlat = reader.GetDouble(reader.GetOrdinal("dest_lat"));
        var destlon = reader.GetDouble(reader.GetOrdinal("dest_lon"));

        var distance = DistanceCalculator.CalculateDistance(originlat, originlon, destlat, destlon);
        return new Route
        {
            RouteId = reader.GetInt32(reader.GetOrdinal("route_id")),
            RouteName = reader.GetString(reader.GetOrdinal("route_name")),
            OriginName = reader.GetString(reader.GetOrdinal("origin_name")),
            DestName = reader.GetString(reader.GetOrdinal("dest_name")),
            CreatedAt = reader.GetDateTime(reader.GetOrdinal("created_at")),
            DistanceKm = distance,
            ActiveShipmentCount = reader.GetInt32(reader.GetOrdinal("active_shipment_count"))
        };


    }
    public async Task<InsertResult> InsertAsync(Route route)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();

        const string sql = @"INSERT INTO routes (route_name, origin_name, dest_name)
   VALUES (@RouteName, @OriginName, @DestName)";
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.Add("@RouteId", SqlDbType.Int).Value = route.RouteId;
        cmd.Parameters.Add("@RouteName", SqlDbType.NVarChar, 128).Value = route.RouteName;
        cmd.Parameters.Add("@OriginName", SqlDbType.NVarChar, 64).Value = route.OriginName;
        cmd.Parameters.Add("@DestName", SqlDbType.NVarChar, 64).Value = route.DestName;
        cmd.Parameters.Add("@CreatedAt", SqlDbType.DateTime).Value = route.CreatedAt;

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
}