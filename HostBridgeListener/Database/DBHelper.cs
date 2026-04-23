using System;
using System.Threading.Tasks;
using MySql.Data.MySqlClient;
using HostBridgeListener.Managers;

namespace HostBridgeListener.Database
{
    public static class DbHelper
    {  
        //private static int connectionTimeout = 120; // 2 minutes
        //private static int connectionTimeout = 300; // 5 minutes

        // Connection configuration variables
        private static string server = DatabaseSettingManager.Config.Connection.Host;
        private static string database = DatabaseSettingManager.Config.Connection.Database;
        private static string username = DatabaseSettingManager.Config.Connection.Username;
        private static string password = DatabaseSettingManager.Config.Connection.Password;
        private static int port = DatabaseSettingManager.Config.Connection.Port;

        private static int connectionTimeout = DatabaseSettingManager.Config.Connection.ConnectionTimeout; // 10 minutes
        private static int minimumPoolSize = DatabaseSettingManager.Config.PoolSettings.MinPoolSize;
        private static int maximumPoolSize = DatabaseSettingManager.Config.PoolSettings.MaxPoolSize; // safer for 16GB RAM

        // Build the connection string using the variables
        private static string connectionString =
            $"Server={server};" +
            $"Port={port};" +
            $"Database={database};" +
            $"Uid={username};" +
            $"Pwd={password};" +
            $"Connection Timeout={connectionTimeout};" +
            $"Pooling=true;" +
            $"MinimumPoolSize={minimumPoolSize};" +
            $"MaximumPoolSize={maximumPoolSize};";

        /// <summary>
        /// Get a new MySqlConnection.
        /// </summary>
        public static MySqlConnection GetConnection()
        {
            var conn = new MySqlConnection(connectionString);
            conn.Open();
            return conn;
        }

        /// <summary>
        /// Execute a non-query command (INSERT, UPDATE, DELETE)
        /// </summary>
        public static int ExecuteNonQuery(string query, params MySqlParameter[] parameters)
        {
            using (var conn = GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            {
                if (parameters != null)
                    cmd.Parameters.AddRange(parameters);

                return cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Execute a scalar query (returns a single value)
        /// </summary>
        public static object ExecuteScalar(string query, params MySqlParameter[] parameters)
        {
            using (var conn = GetConnection())
            using (var cmd = new MySqlCommand(query, conn))
            {
                if (parameters != null)
                    cmd.Parameters.AddRange(parameters);

                return cmd.ExecuteScalar();
            }
        }

        /// <summary>
        /// Execute a query and return a MySqlDataReader
        /// </summary>
        public static MySqlDataReader ExecuteReader(string query, params MySqlParameter[] parameters)
        {
            var conn = GetConnection(); // caller must close connection when done
            var cmd = new MySqlCommand(query, conn);

            if (parameters != null)
                cmd.Parameters.AddRange(parameters);

            return cmd.ExecuteReader(System.Data.CommandBehavior.CloseConnection);
        }

        /// <summary>
        /// Call stored procedure spInsertCollectionMaster synchronously
        /// </summary>
        public static void CallSpInsertCollectionMaster(
        string statementType,
        string maintenanceType,
        string sql,
        out string outErrorMessage,
        out int outLastInsertID)
        {
            using (var conn = GetConnection())
            using (var cmd = new MySqlCommand("spInsertCollectionMaster", conn))
            {
                cmd.CommandType = System.Data.CommandType.StoredProcedure;
                cmd.CommandTimeout = connectionTimeout; // Set timeout for large inserts

                try
                {
                    // Input parameters with explicit types
                    cmd.Parameters.Add("@p_StatementType", MySqlDbType.VarChar, 20).Value = statementType;
                    cmd.Parameters.Add("@p_MaintenanceType", MySqlDbType.VarChar, 50).Value = maintenanceType;
                    cmd.Parameters.Add("@p_SQL", MySqlDbType.LongText).Value = sql; // LongText for large SQL

                    // Output parameters
                    var errorParam = new MySqlParameter("@p_outErrorMessage", MySqlDbType.VarChar, 200)
                    {
                        Direction = System.Data.ParameterDirection.Output
                    };
                    cmd.Parameters.Add(errorParam);

                    var lastIdParam = new MySqlParameter("@p_outLastInsertID", MySqlDbType.Int32)
                    {
                        Direction = System.Data.ParameterDirection.Output
                    };
                    cmd.Parameters.Add(lastIdParam);

                    // Execute
                    cmd.ExecuteNonQuery();

                    // Get output values
                    outErrorMessage = errorParam.Value?.ToString();
                    outLastInsertID = lastIdParam.Value != DBNull.Value ? Convert.ToInt32(lastIdParam.Value) : 0;
                }
                catch (Exception ex)
                {
                    outErrorMessage = $"Database error: {ex.Message}";
                    outLastInsertID = 0;
                    // Optional: log exception here
                }
            }
        }


        /// <summary>
        /// Call stored procedure spInsertCollectionMaster asynchronously
        /// </summary>
        public static async Task<(string ErrorMessage, int LastInsertID)> CallSpInsertCollectionMasterAsync(
        string statementType,
        string maintenanceType,
        string sql)
        {
            using (var conn = new MySqlConnection(connectionString))
            {
                await conn.OpenAsync();

                using (var cmd = new MySqlCommand("spInsertCollectionMaster", conn))
                {
                    cmd.CommandType = System.Data.CommandType.StoredProcedure;
                    cmd.CommandTimeout = connectionTimeout; // increase timeout for large payloads

                    // Input parameters
                    cmd.Parameters.Add("@p_StatementType", MySqlDbType.VarChar, 20).Value = statementType;
                    cmd.Parameters.Add("@p_MaintenanceType", MySqlDbType.VarChar, 50).Value = maintenanceType;
                    cmd.Parameters.Add("@p_SQL", MySqlDbType.LongText).Value = sql; // LongText for large SQL

                    // Output parameters
                    var errorParam = new MySqlParameter("@p_outErrorMessage", MySqlDbType.VarChar, 200)
                    {
                        Direction = System.Data.ParameterDirection.Output
                    };
                    cmd.Parameters.Add(errorParam);

                    var lastIdParam = new MySqlParameter("@p_outLastInsertID", MySqlDbType.Int32)
                    {
                        Direction = System.Data.ParameterDirection.Output
                    };
                    cmd.Parameters.Add(lastIdParam);

                    try
                    {
                        await cmd.ExecuteNonQueryAsync();
                    }
                    catch (Exception ex)
                    {
                        return ($"Database error: {ex.Message}", 0);
                    }

                    string errorMessage = errorParam.Value?.ToString();
                    int lastInsertId = lastIdParam.Value != DBNull.Value ? Convert.ToInt32(lastIdParam.Value) : 0;

                    return (errorMessage, lastInsertId);
                }
            }
        }


        public static async Task<int> CallSpDeleteCollectionDetailAsync(
        string statementType,
        string searchBy,
        string searchValue)
        {
            using (var conn = new MySqlConnection(connectionString))
            {
                await conn.OpenAsync();

                using (var cmd = new MySqlCommand("spDeleteCollectionDetail", conn))
                {
                    cmd.CommandType = System.Data.CommandType.StoredProcedure;
                    cmd.CommandTimeout = connectionTimeout; // increase timeout for large deletes

                    // Input parameters with explicit types
                    cmd.Parameters.Add("@p_StatementType", MySqlDbType.VarChar, 20).Value = statementType;
                    cmd.Parameters.Add("@p_SearchBy", MySqlDbType.VarChar, 50).Value = searchBy;
                    cmd.Parameters.Add("@p_SearchValue", MySqlDbType.VarChar, 100).Value = searchValue;

                    try
                    {
                        int affectedRows = await cmd.ExecuteNonQueryAsync();
                        return affectedRows;
                    }
                    catch (Exception ex)
                    {
                        // Optional: log exception
                        throw new Exception($"Database delete error: {ex.Message}", ex);
                    }
                }
            }
        }

        public static async Task<int> CallSpUpdateCollectionDetailAsync(
        string statementType,
        string searchBy,
        string searchValue)
        {
            using (var conn = new MySqlConnection(connectionString))
            {
                await conn.OpenAsync();

                using (var cmd = new MySqlCommand("spUpdateCollectionDetail", conn))
                {
                    cmd.CommandType = System.Data.CommandType.StoredProcedure;
                    cmd.CommandTimeout = connectionTimeout; // Increase timeout for large updates

                    // Input parameters with explicit types
                    cmd.Parameters.Add("@p_StatementType", MySqlDbType.VarChar, 20).Value = statementType;
                    cmd.Parameters.Add("@p_SearchBy", MySqlDbType.VarChar, 50).Value = searchBy;
                    cmd.Parameters.Add("@p_SearchValue", MySqlDbType.VarChar, 100).Value = searchValue;

                    try
                    {
                        int affectedRows = await cmd.ExecuteNonQueryAsync();
                        return affectedRows;
                    }
                    catch (Exception ex)
                    {
                        // Optional: log error here
                        throw new Exception($"Database update error: {ex.Message}", ex);
                    }
                }
            }
        }

        public static async Task<int> GetTotalProactiveAsync()
        {
            int total = 0;

            using (var conn = new MySqlConnection(connectionString))
            {
                await conn.OpenAsync();

                using (var cmd = new MySqlCommand(
                           "SELECT COUNT(DISTINCT a.TerminalTID) FROM tblposterminal a WHERE a.isActive = 1;", conn))
                {
                    total = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                }
            }

            return total;
        }
    }
}
