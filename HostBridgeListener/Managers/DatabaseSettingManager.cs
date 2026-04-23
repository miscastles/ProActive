using System;
using System.IO;
using Newtonsoft.Json;
using HostBridgeListener.Models;

namespace HostBridgeListener.Managers
{
    public static class DatabaseSettingManager
    {
        // Path to your database JSON config file
        private static readonly string _databaseConfigFile = @"C:\CASTLESTECH_HBL\SETTING\databaseSettings.json";

        // Loaded config accessible globally
        public static DatabaseSetting Config { get; private set; }

        // Load database setting from JSON
        public static void LoadDatabaseSetting()
        {
            try
            {
                if (!File.Exists(_databaseConfigFile))
                {
                    throw new FileNotFoundException("Database setting file not found.", _databaseConfigFile);
                }

                string json = File.ReadAllText(_databaseConfigFile);

                var root = JsonConvert.DeserializeObject<DatabaseRoot>(json);

                if (root == null || root.DatabaseSetting == null)
                {
                    throw new Exception("Invalid database setting configuration.");
                }

                Config = root.DatabaseSetting;

                Console.WriteLine("Database settings loaded successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error loading database settings: " + ex.Message);
                throw;
            }
        }

        // Build MySQL connection string from loaded config
        public static string GetConnectionString()
        {
            if (Config == null)
                throw new Exception("Database settings not loaded.");

            var c = Config.Connection;
            var p = Config.PoolSettings;

            return $"Server={c.Host};Port={c.Port};Database={c.Database};Uid={c.Username};Pwd={c.Password};" +
                   $"Min Pool Size={p.MinPoolSize};Max Pool Size={p.MaxPoolSize};Connection Timeout={c.ConnectionTimeout};";
        }
    }
}
