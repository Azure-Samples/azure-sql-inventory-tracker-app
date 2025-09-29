using System.Data;
using System.Linq;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using InventoryTrackerApp.Core.Models;

namespace InventoryTrackerApp.Core.Services
{
    public class InventoryService
    {
        private readonly string _connectionString;

        public InventoryService(IConfiguration config)
        {
            _connectionString = config["AZURE_SQL_CONN"] 
                ?? throw new InvalidOperationException("AZURE_SQL_CONN variable is not set.");
        }

        public async Task AddInventoryItemAsync(InventoryItem item)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            const string query = @"
                INSERT INTO InventoryItems (Name, Created, Category, ExpirationDate)
                VALUES (@Name, @Created, @Category, @ExpirationDate)";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Name", item.ProductName);
            command.Parameters.AddWithValue("@Created", item.DateAdded == default ? DateTime.UtcNow : item.DateAdded);
            command.Parameters.AddWithValue("@Category", (object?)item.Category ?? DBNull.Value);
            command.Parameters.AddWithValue("@ExpirationDate", (object?)item.ExpirationDate ?? DBNull.Value);

            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        public async Task DeleteInventoryItemAsync(int id)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            const string query = "DELETE FROM InventoryItems WHERE Id = @Id";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", id);

            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        public async Task<InventoryItem?> GetInventoryItemAsync(int id)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            const string query = "SELECT Id, Name, Created, Category, ExpirationDate FROM InventoryItems WHERE Id = @Id";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", id);

            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                return MapInventoryItem(reader);
            }

            return null;
        }

        public async Task<List<InventoryItem>> GetInventoryItemsAsync()
        {
            var items = new List<InventoryItem>();

            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            const string query = "SELECT Id, Name, Created, Category, ExpirationDate FROM InventoryItems";

            await using var command = new SqlCommand(query, connection);
            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            while (await reader.ReadAsync().ConfigureAwait(false))
            {
                items.Add(MapInventoryItem(reader));
            }

            return items;
        }

        public async Task UpdateInventoryItemAsync(InventoryItem item)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            const string query = @"
                UPDATE InventoryItems
                SET Name = @Name, Created = @Created, Category = @Category, ExpirationDate = @ExpirationDate
                WHERE Id = @Id";

            await using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", item.Id);
            command.Parameters.AddWithValue("@Name", item.ProductName);
            command.Parameters.AddWithValue("@Created", item.DateAdded);
            command.Parameters.AddWithValue("@Category", (object?)item.Category ?? DBNull.Value);
            command.Parameters.AddWithValue("@ExpirationDate", (object?)item.ExpirationDate ?? DBNull.Value);

            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        public async Task<InventoryItem?> SearchLexiconAsync(IEnumerable<InventoryItem> candidates, int similarityThreshold = 90)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            await using var command = new SqlCommand("sp_GetSimilarFridgeItemsBatch", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            var productNames = candidates.Select(item => item.ProductName).ToList();

            command.Parameters.AddWithValue("@InputList", string.Join(",", productNames));
            command.Parameters.AddWithValue("@Threshold", similarityThreshold);

            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                return new InventoryItem
                {
                    ProductName = reader.GetString(1),
                    ExpirationDate = candidates.FirstOrDefault()?.ExpirationDate
                };
            }

            return null;
        }

        private static InventoryItem MapInventoryItem(SqlDataReader reader)
        {
            return new InventoryItem
            {
                Id = reader.GetInt32(0),
                ProductName = reader.GetString(1),
                DateAdded = reader.GetDateTime(2),
                Category = reader.IsDBNull(3) ? null : reader.GetString(3),
                ExpirationDate = reader.IsDBNull(4) ? null : reader.GetDateTime(4)
            };
        }
    }
}
