using System;
using System.IO;
using System.Text;
using HostBridgeListener.Enums;

namespace HostBridgeListener.Helpers
{
    public static class Logs
    {
        private static readonly object _lock = new object();
        private static readonly string basePath = @"C:\CASTLESTECH_HBL\LOGS";

        // Default max file size (50 MB) - can be overridden per call
        private const long DefaultMaxFileSizeBytes = 50 * 1024 * 1024;

        private static string GetFileName(string section)
        {
            string datePart = DateTime.Now.ToString("yyyy-MM-dd");
            return Path.Combine(basePath, $"{section}-{datePart}.log");
        }

        private static void WriteToFile(string filePath, string message, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
        {
            lock (_lock)
            {
                if (!Directory.Exists(basePath))
                    Directory.CreateDirectory(basePath);

                // Check file size and delete if exceeds limit
                if (File.Exists(filePath))
                {
                    FileInfo fi = new FileInfo(filePath);
                    if (fi.Length > maxFileSizeBytes)
                    {
                        try
                        {
                            File.Delete(filePath);
                        }
                        catch (Exception ex)
                        {
                            // Optional: handle file delete errors
                            Console.WriteLine($"[LOG ERROR] Cannot delete log file: {ex.Message}");
                        }
                    }
                }

                string logText = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
                File.AppendAllText(filePath, logText, Encoding.UTF8);
            }
        }

        // Section methods with optional maxFileSizeBytes parameter
        public static void Connection(string message, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("connection"), message, maxFileSizeBytes);

        public static void Raw(string hex, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("raw"), hex, maxFileSizeBytes);

        public static void Decode(string message, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("decode"), message, maxFileSizeBytes);

        public static void Extract(string message, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("extract"), message, maxFileSizeBytes);

        public static void Decrypt(string message, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("decrypt"), message, maxFileSizeBytes);

        public static void Database(string message, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("database"), message, maxFileSizeBytes);

        public static void Response(string hex, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("response"), hex, maxFileSizeBytes);

        public static void General(string hex, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
            => WriteToFile(GetFileName("general"), hex, maxFileSizeBytes);
    }
}