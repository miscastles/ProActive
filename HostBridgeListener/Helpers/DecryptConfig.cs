using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using System.IO;

namespace HostBridgeListener.Helpers
{
    public static class DecryptConfig
    {
        private static IConfigurationRoot _config;
        private static readonly string _configFile = "appsettings.json";

        // Static constructor — runs once when first accessed
        static DecryptConfig()
        {
            LoadConfig();
        }

        // Loads the appsettings.json file
        private static void LoadConfig()
        {
            try
            {
                string basePath = AppDomain.CurrentDomain.BaseDirectory;
                string fullPath = Path.Combine(basePath, _configFile);

                Console.WriteLine($"[DEBUG] Searching for config file at: {fullPath}");

                if (!File.Exists(fullPath))
                {
                    Console.WriteLine($"[ERROR] Configuration file not found: {fullPath}");
                    return;
                }

                var builder = new ConfigurationBuilder()
                    .SetBasePath(basePath)
                    .AddJsonFile(_configFile, optional: false, reloadOnChange: true);

                _config = builder.Build();

                Console.WriteLine("[INFO] Configuration loaded successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Failed to load configuration: {ex.Message}");
            }
        }

        // Ensure config is not null before accessing
        private static void EnsureConfigLoaded()
        {
            if (_config == null)
            {
                Console.WriteLine("[WARN] Configuration not loaded. Attempting reload...");
                LoadConfig();
            }
        }

        // Retrieves a key under the 'CardSetting' section
        public static string GetCardSetting(string keyName)
        {
            EnsureConfigLoaded();
            string value = _config?[$"CardSetting:{keyName}"];
            if (string.IsNullOrWhiteSpace(value))
                Console.WriteLine($"[WARN] CardSetting:{keyName} not found or empty.");
            return value;
        }

        // Retrieves a key under the 'ReportSetting' section
        public static string GetReportSetting(string keyName)
        {
            EnsureConfigLoaded();
            string value = _config?[$"ReportSetting:{keyName}"];
            if (string.IsNullOrWhiteSpace(value))
                Console.WriteLine($"[WARN] ReportSetting:{keyName} not found or empty.");
            return value;
        }

        // Retrieves a generic section:key
        public static string GetValue(string section, string keyName)
        {
            EnsureConfigLoaded();
            string value = _config?[$"{section}:{keyName}"];
            if (string.IsNullOrWhiteSpace(value))
                Console.WriteLine($"[WARN] {section}:{keyName} not found or empty.");
            return value;
        }

        // Manually reloads the config file
        public static void Reload()
        {
            try
            {
                _config?.Reload();
                Console.WriteLine("[INFO] Configuration reloaded successfully.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Failed to reload configuration: {ex.Message}");
            }
        }

        // Optional: Display config summary for debugging
        public static void PrintSummary()
        {
            EnsureConfigLoaded();
            Console.WriteLine("[INFO] --- Current Configuration Summary ---");
            Console.WriteLine($"CardSetting.PAN: {_config["CardSetting:PAN"]}");
            Console.WriteLine($"CardSetting.ExpiryDate: {_config["CardSetting:ExpiryDate"]}");
            Console.WriteLine($"CardSetting.TID: {_config["CardSetting:TID"]}");
            Console.WriteLine($"CardSetting.Key: {_config["CardSetting:Key"]}");
            Console.WriteLine($"ReportSetting.PAN: {_config["ReportSetting:PAN"]}");
            Console.WriteLine($"ReportSetting.ExpiryDate: {_config["ReportSetting:ExpiryDate"]}");
            Console.WriteLine($"ReportSetting.TID: {_config["ReportSetting:TID"]}");
            Console.WriteLine($"ReportSetting.Key: {_config["ReportSetting:Key"]}");
            Console.WriteLine("--------------------------------------------");
        }
    }
}
