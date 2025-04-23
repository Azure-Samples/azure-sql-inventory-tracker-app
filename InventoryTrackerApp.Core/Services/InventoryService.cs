using Microsoft.Data.SqlClient;
using InventoryTrackerApp.Core.Models;
using Microsoft.Extensions.Configuration;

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
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            string query = @"
                INSERT INTO InventoryItems (Name, Created, Category, ExpirationDate)
                VALUES (@Name, @Created, @Category, @ExpirationDate)";

            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Name", item.ProductName);
            command.Parameters.AddWithValue("@Created", item.DateAdded);
            command.Parameters.AddWithValue("@Category", (object?)item.Category ?? DBNull.Value);
            command.Parameters.AddWithValue("@ExpirationDate", (object?)item.ExpirationDate ?? DBNull.Value);

            await command.ExecuteNonQueryAsync();
        }

        public async Task<List<InventoryItem>> GetInventoryItemsAsync()
        {
            var items = new List<InventoryItem>();

            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            string query = "SELECT Id, Name, Created, Category, ExpirationDate FROM InventoryItems";
            using var command = new SqlCommand(query, connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                items.Add(new InventoryItem
                {
                    Id = reader.GetInt32(0),
                    ProductName = reader.GetString(1),
                    DateAdded = reader.GetDateTime(2),
                    Category = reader.IsDBNull(3) ? null : reader.GetString(3),
                    ExpirationDate = reader.IsDBNull(4) ? null : reader.GetDateTime(4)
                });
            }

            return items;
        }

        public async Task UpdateInventoryItemAsync(InventoryItem item)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            string query = @"
                UPDATE InventoryItems
                SET Name = @Name, DateAdded = @DateAdded, Category = @Category, ExpirationDate = @ExpirationDate
                WHERE Id = @Id";

            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", item.Id);
            command.Parameters.AddWithValue("@Name", item.ProductName);
            command.Parameters.AddWithValue("@DateAdded", item.DateAdded);
            command.Parameters.AddWithValue("@Category", (object?)item.Category ?? DBNull.Value);
            command.Parameters.AddWithValue("@ExpirationDate", (object?)item.ExpirationDate ?? DBNull.Value);

            await command.ExecuteNonQueryAsync();
        }
    }
}
