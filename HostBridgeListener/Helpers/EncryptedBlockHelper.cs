using System;
using System.Diagnostics;

namespace HostBridgeListener.Helpers
{
    public class EncryptedBlockResult
    {
        public string RawData { get; set; }
        public int LengthRawDataBytes { get; set; }

        public string Version { get; set; }
        public string EncryptionType { get; set; }

        public string LengthHex { get; set; }
        public int LengthBytes { get; set; }
        public int LengthDecimal { get; set; }

        public string EncryptedBlock { get; set; }
        public bool IsTruncated { get; set; }

        public int SearchKeyOffset { get; set; }
        public int SearchPatteryKeyOffset { get; set; }

        public string PAN { get; set; }
        public string Expiry { get; set; }
    }

    public static class EncryptedBlockHelper
    {
        public static EncryptedBlockResult GetEncryptedBlock(string rawData, string searchKey, string searchHeaderKey, Action<string> logAction = null)
        {

            logAction?.Invoke($"[DEBUG] SearchKey: {searchKey}\r\n");
            logAction?.Invoke($"[DEBUG] searchHeaderKey: {searchHeaderKey}\r\n");

            Debug.WriteLine("searchKey="+ searchKey);
            Debug.WriteLine("searchHeaderKey=" + searchHeaderKey);

            if (string.IsNullOrWhiteSpace(rawData))
                return null;

            if (string.IsNullOrWhiteSpace(searchKey))
                return null;

            if (string.IsNullOrWhiteSpace(searchHeaderKey))
                return null;

            // Define fixed version and encryption type
            string versionFixed = "01";
            string encTypeFixed = "01";
            
            // Search for searchKey + version + encType
            string searchPattern = searchKey + versionFixed + encTypeFixed;
            int index = rawData.IndexOf(searchPattern, StringComparison.Ordinal);
            if (index < 0)
                return null;

            string headerPattern = searchHeaderKey;
            int indexHeader = rawData.IndexOf(headerPattern, StringComparison.Ordinal);
            if (indexHeader < 0)
                return null;

            int pointer = index + searchKey.Length;

            int pointerHeader = indexHeader + searchHeaderKey.Length;

            // Ensure we have enough characters for version, encType, and lengthHex
            if (pointer + 8 > rawData.Length)
                return null;

            // Extract version and encryption type
            string version = rawData.Substring(pointer, 2);
            pointer += 2;

            string encType = rawData.Substring(pointer, 2);
            pointer += 2;

            // Extract length of encrypted block
            string lengthHex = rawData.Substring(pointer, 4);
            pointer += 4;

            if (!int.TryParse(lengthHex, System.Globalization.NumberStyles.HexNumber, null, out int lengthBytes))
                return null;

            int actualHexLength = int.Parse(lengthHex) * 2;

            // Ensure we do not exceed rawData length
            if (pointer + actualHexLength > rawData.Length)
                actualHexLength = rawData.Length - pointer; // truncated block

            string encryptedBlock = rawData.Substring(pointer, actualHexLength);

            // get PAN and Expiry
            string pan = rawData.Substring(pointerHeader, 4);
            pointerHeader += 34;

            string expiry = rawData.Substring(pointerHeader, 4);

            // Debug info
            Debug.WriteLine($"Raw Data = {rawData}");
            Debug.WriteLine($"version = {version}");
            Debug.WriteLine($"encType = {encType}");
            Debug.WriteLine($"lengthHex = {lengthHex}");
            Debug.WriteLine($"Raw Data Actual Length = {rawData.Length}");
            Debug.WriteLine($"Encrypted Block Actual Length = {actualHexLength}");
            Debug.WriteLine($"SearchKey Offset = {index}");            
            Debug.WriteLine($"SearchPatternKey Offset = {indexHeader}");
            Debug.WriteLine($"PAN = {pan}");
            Debug.WriteLine($"Expiry = {expiry}");


            logAction?.Invoke($"[DEBUG] Raw Data Actual Length: {rawData.Length}\r\n");
            logAction?.Invoke($"[DEBUG] Encrypted Block Actual Length: {actualHexLength}\r\n");
            logAction?.Invoke($"[DEBUG] SearchKey Offset: {index}\r\n");
            logAction?.Invoke($"[DEBUG] SearchPatternKey Offset: {indexHeader}\r\n");
            logAction?.Invoke($"[DEBUG] PAN: {pan}\r\n");
            logAction?.Invoke($"[DEBUG] Expiry: {expiry}\r\n");
            logAction?.Invoke($"=========================================\r\n");

            return new EncryptedBlockResult
            {
                RawData = rawData,
                LengthRawDataBytes = rawData.Length / 2,

                Version = version,
                EncryptionType = encType,

                LengthHex = lengthHex,
                LengthBytes = lengthBytes,

                EncryptedBlock = encryptedBlock,

                SearchKeyOffset = index,

                SearchPatteryKeyOffset = indexHeader,
                PAN = pan,
                Expiry = expiry
            };
        }

        public static void DebugPrintBlock(EncryptedBlockResult result)
        {
            if (result == null)
            {
                Debug.WriteLine("EncryptedBlockResult is null");
                return;
            }

            Debug.WriteLine($"Published Version: 1.0.0.0");
            Debug.WriteLine($"Executable File Version: 1.0.0.0");

            if (result.IsTruncated)
                Debug.WriteLine($"WARNING: MESSAGE TRUNCATED. Expected {result.LengthBytes} bytes ({result.LengthBytes * 2} hex chars), only {result.EncryptedBlock.Length} hex chars available.");

            Debug.WriteLine($"---DEBUGGING---");
            Debug.WriteLine($"VERSION: {result.Version}");
            Debug.WriteLine($"ENCRYPTION TYPE: {result.EncryptionType}");
            Debug.WriteLine($"RAW DATA LENGTH (Bytes): {result.LengthRawDataBytes}");
            Debug.WriteLine($"RAW DATA ACTUAL LENGTH: {result.RawData.Length}");
            Debug.WriteLine($"RAW DATA: \n{result.RawData}");
            Debug.WriteLine($"LENGTH HEX: {result.LengthHex}");
            Debug.WriteLine($"LENGTH BYTES: {result.LengthBytes}");            
            Debug.WriteLine($"SEARCH KEY POSITION: {result.SearchKeyOffset}");
            Debug.WriteLine($"ENCRYPTED BLOCK: \n{result.EncryptedBlock}");

            Debug.WriteLine($"SEARCH PATTERN KEY POSITION: {result.SearchPatteryKeyOffset}");
            Debug.WriteLine($"PAN: {result.PAN}");
            Debug.WriteLine($"Expiry: {result.Expiry}");

        }
        
    }
}