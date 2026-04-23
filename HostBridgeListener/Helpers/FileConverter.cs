using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace HostBridgeListener.Helpers
{
    public static class FileConverter
    {
        public static string CleanReportFile(string inputPath, string filename)
        {
            if (!File.Exists(inputPath))
                throw new FileNotFoundException("File not found.", inputPath);

            // Output file path
            string outputPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"{filename}_clean.txt");

            // Regex to remove control characters
            string controlCharPattern = @"[\x00-\x1F\x7F]";

            var cleanedLines = new List<string>();

            using (StreamReader reader = new StreamReader(inputPath))
            using (StreamWriter writer = new StreamWriter(outputPath))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    // Remove control characters
                    string cleaned = Regex.Replace(line, controlCharPattern, "");

                    // Remove leading printer remnants like W, F, LHW, etc.
                    cleaned = Regex.Replace(cleaned, @"^(LHW|LW|HW|W|F)\s*", "", RegexOptions.IgnoreCase);

                    // Trim remaining spaces
                    cleaned = cleaned.Trim();

                    // Skip empty lines
                    if (!string.IsNullOrWhiteSpace(cleaned))
                    {
                        writer.WriteLine(cleaned);
                        cleanedLines.Add(cleaned);
                    }
                }
            }

            Console.WriteLine("Cleaning complete. Output file saved to:");
            Console.WriteLine(outputPath);

            // Generate JSON from cleaned lines
            return GetJSONFromLines(cleanedLines);
        }

        /// <summary>
        /// Converts a list of lines into JSON with Tag1, Tag2, ...
        /// </summary>
        /// <param name="lines">List of cleaned lines.</param>
        /// <returns>JSON string.</returns>
        private static string GetJSONFromLines(List<string> lines)
        {
            var jsonDict = new Dictionary<string, string>();
            for (int i = 0; i < lines.Count; i++)
            {
                string key = $"Tag{i + 1}";
                jsonDict[key] = lines[i];
            }

            return JsonConvert.SerializeObject(jsonDict, Formatting.Indented);
        }

    }
}
