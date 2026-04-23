using System;
using System.IO;
using Newtonsoft.Json;
using HostBridgeListener.Models;

namespace HostBridgeListener.Managers
{
    public static class SystemSettingManager
    {
        private static readonly string _systemConfigFile = @"C:\CASTLESTECH_HBL\SETTING\systemSettings.json";

        public static SystemSetting Config { get; private set; }

        public static void LoadSystemSetting()
        {
            try
            {
                if (!File.Exists(_systemConfigFile))
                {
                    throw new FileNotFoundException("System setting file not found.", _systemConfigFile);
                }

                string json = File.ReadAllText(_systemConfigFile);

                var root = JsonConvert.DeserializeObject<SystemRoot>(json);

                if (root == null || root.SystemSetting == null)
                {
                    throw new Exception("Invalid system setting configuration.");
                }

                Config = root.SystemSetting;

                Console.WriteLine("System settings loaded successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error loading system settings: " + ex.Message);
                throw;
            }
        }

        public static string GetDescription()
        {
            if (Config == null)
                return null;
            return Config.Description;
        }

        public static string GetRestartTime()
        {
            if (Config == null)
                return null;
            return Config.RestartTime;
        }

        public static bool IsAutoStartEnabled()
        {
            if (Config == null)
                return false;
            return Config.AutoStart == 1;
        }

        public static bool IsExcludeReceiptEnabled()
        {
            if (Config == null)
                return false;
            return Config.ExcludeReceipt == 1;
        }

        public static int RefreshMetrics()
        {
            if (Config == null)
                return 1000;

            return Config.RefreshMetrics;
        }

        public static int RefresProactive()
        {
            if (Config == null)
                return 10000;

            return Config.RefreshProactive;
        }

        public static int GetLoggingValue(string tag)
        {
            if (Config?.Logging == null)
                return 0;

            switch (tag)
            {
                case "General": return Config.Logging.General;
                case "Dump": return Config.Logging.Dump;
                case "Receipt": return Config.Logging.Receipt;
                case "Raw": return Config.Logging.Raw;
                case "Decode": return Config.Logging.Decode;
                case "Decrypt": return Config.Logging.Decrypt;
                default: return 0;
            }
        }

        // Optional helper as bool
        public static bool IsLoggingEnabled(string tag)
        {
            return GetLoggingValue(tag) == 1;
        }

    }
}
