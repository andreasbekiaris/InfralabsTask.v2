using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using InfraApi.Models;
using InfraApi.Options;
namespace InfraApi.Repositories;

public class SqlPositionRepository : IPositionRepository
{
    private readonly string _connectionString;


    public SqlPositionRepository(IOptions<ConnectionStringOptions> options)
    {
        _connectionString = options.Value.DefaultConnection;
    }

    public async Task<IReadOnlyList<Position>> GetAllAsync()
    {
        var positions = new List<Position>();
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand("SELECT pos_name, pos_lat, pos_lon FROM positions ORDER BY pos_name ASC", conn);

        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            positions.Add(new Position
            {


                Name = reader.GetString(reader.GetOrdinal("pos_name")),
                Lat = reader.GetDouble(reader.GetOrdinal("pos_lat")),
                Lon = reader.GetDouble(reader.GetOrdinal("pos_lon"))
            });
        }
        return positions;
    }
    public async Task<Position?> GetByNameAsync(string name)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(@"
   SELECT pos_name, pos_lat, pos_lon
FROM positions
WHERE pos_name = @Name", conn);

        cmd.Parameters.Add("@Name", SqlDbType.NVarChar).Value = name;
        await using var reader = await cmd.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return null;
        return new Position
        {
            Name = reader.GetString(reader.GetOrdinal("pos_name")),
            Lat = reader.GetDouble(reader.GetOrdinal("pos_lat")),
            Lon = reader.GetDouble(reader.GetOrdinal("pos_lon"))
        };



    }
    public async Task<InsertResult> InsertAsync(Position position)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(@"INSERT INTO positions(pos_name,pos_lat,pos_lon) VALUES (@name,@lat,@lon)", conn);
        cmd.Parameters.Add("@name", SqlDbType.NVarChar, 64).Value = position.Name;
        cmd.Parameters.Add("@lat", SqlDbType.Float).Value = position.Lat;
        cmd.Parameters.Add("@lon", SqlDbType.Float).Value = position.Lon;
        try
        {
            await cmd.ExecuteNonQueryAsync();
            return InsertResult.Success;
        }
        catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
        {

            return InsertResult.DuplicateKey;
        }
    }

}

