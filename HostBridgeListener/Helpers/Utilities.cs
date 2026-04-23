using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using Newtonsoft.Json.Linq;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HostBridgeListener.Helpers
{
    public class Utilities
    {
        public static string[] searchKeyMap = { "11111111", "22222222" };

        public static string getCurrentDateTime()
        {
            string pOutput = "0000-00-00 00:00:00";
            DateTime CurrentDateTime = DateTime.Now;

            pOutput = CurrentDateTime.ToString("yyyy-MM-dd HH:mm:ss");

            return pOutput;
        }

        public static string getCurrentDate()
        {
            string pOutput = "0000-00-00";
            DateTime CurrentDateTime = DateTime.Now;

            pOutput = CurrentDateTime.ToString("yyyy-MM-dd");

            return pOutput;
        }

        public static string getCurrentTime()
        {
            string pOutput = "00:00:00";
            DateTime CurrentDateTime = DateTime.Now;

            pOutput = CurrentDateTime.ToString("HH:mm:ss");

            return pOutput;
        }

        public static (string ClientIP, int ClientPort) ParseClientConnection(string clientEndPoint)
        {
            if (string.IsNullOrWhiteSpace(clientEndPoint))
                throw new ArgumentException("Client endpoint is null or empty.");

            string[] parts = clientEndPoint.Split(':');

            if (parts.Length != 2)
                throw new ArgumentException("Invalid client endpoint format. Expected format: IP:Port");

            string clientIP = parts[0];

            if (!int.TryParse(parts[1], out int clientPort))
                throw new ArgumentException("Port is not a valid integer.");

            return (clientIP, clientPort);
        }

        public static string Insert<T>(T model)
        {
            // Use reflection to get the property values.
            var propertyValues = GetModelProperties(model);

            // Apply string cleanup and delimiter here.
            var cleanedValues = propertyValues.Select(value => $"'{(value)}'");

            // Comma Delimited
            return $"({string.Join(",", cleanedValues)})";
        }

        private static string[] GetModelProperties<T>(T model)
        {
            // Use reflection to get the property values.
            var propertyValues = typeof(T).GetProperties().Select(prop => prop.GetValue(model)?.ToString());

            return propertyValues.ToArray();
        }

        public static string parseDelimitedString(string pString, char pDelimeter, int startIndex)
        {
            string sTemp = "";
            string[] arrString = pString.Split(pDelimeter);
            int iCount = arrString.Length;
            int iLineNo = startIndex;

            if (iCount > 0)
            {
                sTemp = Environment.NewLine;

                for (int i = 0; i < iCount; i++)
                {
                    sTemp = sTemp +
                           "[" + iLineNo + "]" +
                           " > " + "{" + arrString[i].ToString() + "}" + Environment.NewLine;

                    iLineNo++;
                }

                Debug.WriteLine("--parseDelimitedString--");
                Debug.WriteLine("Len=" + pString.Length + ",pString=" + pString);
                Debug.WriteLine("pDelimeter=" + pDelimeter);
                Debug.WriteLine("+++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++");
                Debug.WriteLine(sTemp);
                Debug.WriteLine("+++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++");
            }

            return sTemp;

        }
        
        public static string GetTagValue(string json, string tagName)
        {
            if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(tagName))
                return string.Empty;

            try
            {
                JObject obj = JObject.Parse(json);
                JToken token = obj[tagName];

                return token != null ? token.ToString().Trim() : string.Empty;
            }
            catch
            {
                // Optional: log or handle JSON parsing errors here
                return string.Empty;
            }
        }

        public static string ExtractIdFromTag(string tagValue, string idType)
        {
            if (string.IsNullOrWhiteSpace(tagValue))
                return string.Empty;

            // Match patterns like "Response Code 87" or "Response Code: 87"
            string pattern = $@"{Regex.Escape(idType)}\s*:?\s*([0-9A-Za-z]+)";
            Match match = Regex.Match(tagValue, pattern, RegexOptions.IgnoreCase);

            return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
        }


        public static string ComputeMD5(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            using (var md5 = MD5.Create())
            {
                byte[] inputBytes = Encoding.UTF8.GetBytes(input);
                byte[] hashBytes = md5.ComputeHash(inputBytes);
                StringBuilder sb = new StringBuilder();
                foreach (var b in hashBytes)
                    sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static bool IsNumeric(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            // Try parsing as double (can also use decimal or int depending on your needs)
            return double.TryParse(value, out _);
        }

        public static string GetValueFromJson(string jsonString, string searchKey)
        {
            if (string.IsNullOrWhiteSpace(jsonString) || string.IsNullOrWhiteSpace(searchKey))
                return string.Empty;

            try
            {
                JObject json = JObject.Parse(jsonString);

                foreach (var prop in json.Properties())
                {
                    string value = prop.Value?.ToString() ?? string.Empty;

                    // Check if the current value contains the searchKey
                    if (value.IndexOf(searchKey, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        // Extract the data after searchKey
                        Match match = Regex.Match(value, Regex.Escape(searchKey) + @"\s*([^\s]+)");
                        if (match.Success)
                            return match.Groups[1].Value.Trim();
                    }
                }
            }
            catch (Exception)
            {
                // You can log the error here if needed
            }

            return string.Empty;
        }

        public static string FindSearchKey(string hexDump, string[] searchKeyMap)
        {
            if (string.IsNullOrEmpty(hexDump) || searchKeyMap == null || searchKeyMap.Length == 0)
                return null;

            foreach (var key in searchKeyMap)
            {
                if (!string.IsNullOrEmpty(key) && hexDump.Contains(key))
                    return key;
            }

            return null; // none found
        }

        public static string getMasterKey(string PAN, string ExpiryDate, string TID)
        {
            string key = "";

            key = AsciiHexConverter.AsciiToHex($"{PAN}{ExpiryDate}{TID}");

            //AppendText($"[MASTER KEY] key: [{key}]\r\n");

            return key;
        }
    }
}
