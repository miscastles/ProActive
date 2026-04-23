using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Extensions.Configuration;
using System.Diagnostics;
using HostBridgeListener.Enums;

namespace HostBridgeListener.Helpers
{
    // Represents a single field’s offset and length
    public class FieldOffset
    {
        public int Offset { get; set; }
        public int Length { get; set; }
    }

    // Holds all fields for a given message type
    public class FieldMap
    {
        public FieldOffset PAN { get; set; }
        public FieldOffset ExpiryDate { get; set; }
        public FieldOffset TID { get; set; }
        public FieldOffset EncryptedBlock { get; set; }
    }

    // Describes one complete offset configuration section
    public class MessageOffsetSetting
    {
        public string Description { get; set; }
        public FieldMap Fields { get; set; }
    }

    /// <summary>
    /// Helper class for loading and retrieving message offset settings
    /// </summary>
    public static class MessageOffsetConfig
    {
        private static IConfigurationRoot _offsetConfig;       // for offsetSettings.json
        private static IConfigurationRoot _messageTypesConfig; // for messageTypes.json

        private static readonly string _offsetConfigFile = @"C:\CASTLESTECH_HBL\SETTING\offsetSettings.json";
        private static readonly string _messageTypesFile = @"C:\CASTLESTECH_HBL\SETTING\messageTypes.json";

        // ============================================
        // LOAD CONFIGURATIONS
        // ============================================

        public static void LoadOffsetConfig(Action<string> logAction = null)
        {
            try
            {
                if (!File.Exists(_offsetConfigFile))
                {
                    logAction?.Invoke($"[ERROR] offsetSettings.json file not found: {_offsetConfigFile}");
                    return;
                }

                var builder = new ConfigurationBuilder()
                    .SetBasePath(Path.GetDirectoryName(_offsetConfigFile))
                    .AddJsonFile(Path.GetFileName(_offsetConfigFile), optional: false, reloadOnChange: true);

                _offsetConfig = builder.Build();
                logAction?.Invoke($"[INFO] offsetSettings.json loaded successfully from {_offsetConfigFile}");
            }
            catch (Exception ex)
            {
                logAction?.Invoke($"[ERROR] Failed to load offsetsettings.json: {ex.Message}");
            }
        }

        private static void LoadMessageTypesConfig(Action<string> logAction = null)
        {
            try
            {
                if (!File.Exists(_messageTypesFile))
                {
                    logAction?.Invoke($"[ERROR] messageTypes.json file not found: {_messageTypesFile}");
                    return;
                }

                var builder = new ConfigurationBuilder()
                    .SetBasePath(Path.GetDirectoryName(_messageTypesFile))
                    .AddJsonFile(Path.GetFileName(_messageTypesFile), optional: false, reloadOnChange: true);

                _messageTypesConfig = builder.Build();
                logAction?.Invoke($"[INFO] messageTypes.json loaded successfully from {_messageTypesFile}");
            }
            catch (Exception ex)
            {
                logAction?.Invoke($"[ERROR] Failed to load messageTypes.json: {ex.Message}");
            }
        }

        // ============================================
        // GET OFFSET SETTINGS
        // ============================================

        public static MessageOffsetSetting GetMessageOffsetSetting(string messageType, Action<string> logAction = null)
        {
            if (_offsetConfig == null)
            {
                logAction?.Invoke($"[INFO] offsetSettings.json not yet loaded, attempting to load...");
                LoadOffsetConfig(logAction);
            }

            if (_offsetConfig == null)
            {
                logAction?.Invoke($"[ERROR] Offset configuration not loaded: {_offsetConfigFile}");
                return null;
            }

            var section = _offsetConfig.GetSection(messageType);
            if (!section.Exists())
            {
                logAction?.Invoke($"[WARN] Offset section '{messageType}' not found in {_offsetConfigFile}.");
                return null;
            }

            var setting = section.Get<MessageOffsetSetting>();
            if (setting?.Fields == null)
            {
                logAction?.Invoke($"[WARN] Fields not found under '{messageType}' in offsetSettings.json.");
                return null;
            }

            logAction?.Invoke($"[INFO] Offset setting for '{messageType}' loaded successfully.");
            return setting;
        }

        // ============================================
        // DETECT MESSAGE TYPE
        // ============================================

        /// <summary>
        /// Detect message type by first 3 bytes (bytePrefix + hexPrefix)
        /// </summary>
        public static string DetectMessageType(string hexData, Action<string> logAction = null)
        {
            try
            {
                // Ensure messageTypes.json is loaded
                if (_messageTypesConfig == null)
                {
                    logAction?.Invoke("[INFO] messageTypes.json not yet loaded, attempting to load...");
                    LoadMessageTypesConfig(logAction);
                }

                if (_messageTypesConfig == null)
                {
                    logAction?.Invoke($"[ERROR] messageTypes.json not loaded! [{_messageTypesFile}]\r\n");
                    return "Unknown";
                }

                if (string.IsNullOrEmpty(hexData) || hexData.Length < 40)
                {
                    logAction?.Invoke("[WARN] Hex data is null, empty, or too short.\r\n");
                    return "Unknown";
                }

                // Extract HexPrefix at offset 36
                string hexPrefix = hexData.Substring(36, 4);

                // Adjust prefix if needed (custom logic)
                if (!hexPrefix.Equals(Enums.Enum.MasterKey.REPORT))
                    hexPrefix = Enums.Enum.MasterKey.SW_HW;

                Debug.WriteLine("hexPrefix=" + hexPrefix);
                logAction?.Invoke($"[DEBUG] HexPrefix=[{hexPrefix}]\r\n");

                var messageTypesSection = _messageTypesConfig.GetSection("MessageTypes");
                if (!messageTypesSection.Exists())
                {
                    logAction?.Invoke($"[ERROR] 'MessageTypes' section not found in messageTypes.json.\r\n");
                    return "Unknown";
                }

                var messageTypes = messageTypesSection.GetChildren().ToList();
                logAction?.Invoke($"[DEBUG] MessageTypes count={messageTypes.Count}\r\n");

                foreach (var msgType in messageTypes)
                {
                    string name = msgType["Name"];
                    var signatures = msgType.GetSection("Signatures").GetChildren().ToList();

                    foreach (var sig in signatures)
                    {
                        string type = sig["Type"];
                        string value = sig["Value"];

                        if (type == "HexPrefix" && value.Equals(hexPrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            logAction?.Invoke($"[INFO] Message type detected: {name}\r\n");
                            return name;
                        }
                    }
                }

                logAction?.Invoke($"[WARN] No matching message type found in messageTypes.json.\r\n");
                return "Unknown";
            }
            catch (Exception ex)
            {
                logAction?.Invoke($"[ERROR] DetectMessageType failed: {ex.Message}. [{_messageTypesFile}]\r\n");
                return "Unknown";
            }
        }
    }
}
