using System;
using System.IO;
using Newtonsoft.Json;
using HostBridgeListener.Models;

namespace HostBridgeListener.Managers
{
    public static class ServerSettingManager
    {
        // Path to your JSON config file
        private static readonly string _serverConfigFile = @"C:\CASTLESTECH_HBL\SETTING\serverSettings.json";

        // Loaded config accessible globally
        public static ServerSetting Config { get; private set; }

        // Load server setting from JSON
        public static void LoadServerSetting()
        {
            try
            {
                if (!File.Exists(_serverConfigFile))
                {
                    throw new FileNotFoundException("Server setting file not found.", _serverConfigFile);
                }

                string json = File.ReadAllText(_serverConfigFile);

                var root = JsonConvert.DeserializeObject<ServerRoot>(json);

                if (root == null || root.ServerSetting == null)
                {
                    throw new Exception("Invalid server setting configuration.");
                }

                Config = root.ServerSetting;

                Console.WriteLine("Server settings loaded successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error loading server settings: " + ex.Message);
                throw;
            }
        }

        public static string GetBaseUrl()
        {
            if (Config == null)
                throw new Exception("Server settings not loaded.");

            return $"{Config.BaseUrl.TrimEnd('/')}";
        }

        public static string GetEndPoint()
        {
            if (Config == null)
                throw new Exception("Server settings not loaded.");

            return $"{Config.EndPoint.TrimEnd('/')}";
        }

        // Build full API URL from BaseUrl + EndPoint
        public static string GetFullUrl()
        {
            if (Config == null)
                throw new Exception("Server settings not loaded.");

            return $"{Config.BaseUrl.TrimEnd('/')}/{Config.EndPoint.TrimStart('/')}";
        }
    }
}
