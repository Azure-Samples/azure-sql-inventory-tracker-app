using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using InventoryManagementAPI.Models;
using System.Data;

namespace InventoryManagementAPI.Services
{
    public class InventoryService
    {
        private readonly string _connectionString;

        public InventoryService(IConfiguration config)
        {
            _connectionString = config["AZURE_SQL_CONN"] 
                ?? throw new InvalidOperationException("AZURE_SQL_CONN variable is not set.");
        }

        public async Task<InventoryItem?> SearchLexicon(List<InventoryItem> products, int similarityThreshold = 90)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    await connection.OpenAsync();
                    using var command = new SqlCommand("sp_GetSimilarFridgeItemsBatch", connection)
                    {
                        CommandType = CommandType.StoredProcedure
                    };

                    var productNames = products.Select(item => item.ProductName).ToList();

                    command.Parameters.AddWithValue("@InputList", string.Join(",", productNames));
                    command.Parameters.AddWithValue("@Threshold", similarityThreshold);

                    using var reader = await command.ExecuteReaderAsync();

                    while (await reader.ReadAsync())
                    {
                        return new InventoryItem
                        {
                            ProductName = reader.GetString(1),
                            //Category = reader.IsDBNull(3) ? null : reader.GetString(3),
                            ExpirationDate = products.FirstOrDefault()?.ExpirationDate ?? null
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Error searching inventory item", ex);
            }
            return null;

        }


        public async Task<InventoryItem?> GetInventoryItemAsync(int id)
        {
            using (var connection = new SqlConnection(_connectionString))
            {
                await connection.OpenAsync();
                string query = "SELECT Id, Name, Created, Category, ExpirationDate FROM InventoryItems WHERE Id = @Id";
                using var command = new SqlCommand(query, connection);
                command.Parameters.AddWithValue("@Id", id);
                using var reader = await command.ExecuteReaderAsync();
                if (await reader.ReadAsync())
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
            return null;
        }

        public async Task DeleteInventoryItemAsync(int id)
        {
            using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            string query = "DELETE FROM InventoryItems WHERE Id = @Id";
            using var command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@Id", id);
            await command.ExecuteNonQueryAsync();
        }


        public async Task AddInventoryItemAsync(InventoryItem item)
        {
            try
            {
                using (var connection = new SqlConnection(_connectionString))
                {
                    await connection.OpenAsync();

                    string query = @"
                INSERT INTO InventoryItems (Name, Created, ExpirationDate)
                VALUES (@Name, @Created, @ExpirationDate)";

                    using var command = new SqlCommand(query, connection);
                    command.Parameters.AddWithValue("@Name", item.ProductName);
                    command.Parameters.AddWithValue("@Created", DateTime.Now);
                    //command.Parameters.AddWithValue("@Category", (object?)item.Category ?? DBNull.Value);
                    command.Parameters.AddWithValue("@ExpirationDate", (object?)item.ExpirationDate ?? DBNull.Value);

                    await command.ExecuteNonQueryAsync();
                }
            }
            catch (Exception ex)
            {
                // Handle exception (log it, rethrow it, etc.)
                throw new Exception("Error adding inventory item", ex);
            }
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

            await connection.CloseAsync();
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
