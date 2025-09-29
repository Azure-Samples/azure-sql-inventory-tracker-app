using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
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

        public async Task<CanonicalResolution?> ResolveSynonymAsync(string normalizedRaw)
        {
            if (string.IsNullOrWhiteSpace(normalizedRaw))
            {
                return null;
            }

            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            await using var command = new SqlCommand("dbo.SynonymResolve", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            command.Parameters.Add("@Raw", SqlDbType.NVarChar, 200).Value = normalizedRaw;

            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                return new CanonicalResolution
                {
                    CanonicalId = reader.GetInt32(reader.GetOrdinal("CanonicalId")),
                    CanonicalName = reader.GetString(reader.GetOrdinal("CanonicalName")),
                    Category = reader.IsDBNull(reader.GetOrdinal("Category"))
                        ? null
                        : reader.GetString(reader.GetOrdinal("Category")),
                    Confidence = ReadNumeric(reader, "Score"),
                    Source = "cache"
                };
            }

            return null;
        }

        public async Task<CanonicalResolution?> ResolveCatalogAsync(string productCore)
        {
            if (string.IsNullOrWhiteSpace(productCore))
            {
                return null;
            }

            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            await using var command = new SqlCommand("dbo.LexiconFuzzyResolve", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            command.Parameters.Add("@ProductCore", SqlDbType.NVarChar, 200).Value = productCore;

            await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);

            if (await reader.ReadAsync().ConfigureAwait(false))
            {
                var score = ReadNumeric(reader, "Score");
                if (score > 1)
                {
                    score /= 100d;
                }

                return new CanonicalResolution
                {
                    CanonicalId = reader.GetInt32(reader.GetOrdinal("CanonicalId")),
                    CanonicalName = reader.GetString(reader.GetOrdinal("CanonicalName")),
                    Category = reader.IsDBNull(reader.GetOrdinal("Category"))
                        ? null
                        : reader.GetString(reader.GetOrdinal("Category")),
                    Confidence = score,
                    Source = "rule"
                };
            }

            return null;
        }

        public async Task UpsertSynonymAsync(string normalizedRaw, int canonicalId, string source, double confidence)
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            await using var command = new SqlCommand("dbo.UpsertSynonym", connection)
            {
                CommandType = CommandType.StoredProcedure
            };

            command.Parameters.Add("@Raw", SqlDbType.NVarChar, 200).Value = normalizedRaw;
            command.Parameters.Add("@CanonicalId", SqlDbType.Int).Value = canonicalId;
            command.Parameters.Add("@Source", SqlDbType.NVarChar, 50).Value = source;

            var confidenceParam = command.Parameters.Add("@Confidence", SqlDbType.Decimal);
            confidenceParam.Precision = 4;
            confidenceParam.Scale = 3;
            confidenceParam.Value = Math.Min(Math.Max(Convert.ToDecimal(confidence, CultureInfo.InvariantCulture), 0m), 1m);

            await command.ExecuteNonQueryAsync().ConfigureAwait(false);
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

        private static double ReadNumeric(SqlDataReader reader, string column)
        {
            var value = reader[column];

            if (value is DBNull || value is null)
            {
                return 0d;
            }

            return value switch
            {
                double d => d,
                float f => f,
                decimal dec => (double)dec,
                int i => i,
                long l => l,
                _ => Convert.ToDouble(value, CultureInfo.InvariantCulture)
            };
        }
    }
}
