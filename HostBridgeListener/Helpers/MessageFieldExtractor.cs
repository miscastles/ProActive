using System;
using System.Diagnostics;

namespace HostBridgeListener.Helpers
{
    public static class MessageFieldExtractor
    {
        public static (string PAN, string ExpiryDate, string TID, string EncryptedBlock) ExtractFields(
            string rawHex,
            MessageOffsetSetting offsets,
            Action<string> logAction = null)
        {
            if (string.IsNullOrEmpty(rawHex) || offsets == null)
            {
                logAction?.Invoke("[ERROR] RawHex or offsets are null.\r\n");
                return ("", "", "", "");
            }

            try
            {
                logAction?.Invoke($"[RAW HEX] Length={rawHex.Length} chars\r\n");

                // Simple substring extraction
                string oDesc = offsets.Description;
                string oFields = offsets.Fields.ToString();
                string ofieldsPAN = offsets.Fields.PAN.ToString();
                string ofieldsExp = offsets.Fields.ExpiryDate.ToString();
                string ofieldsTid = offsets.Fields.TID.ToString();
                string ofieldsBlock = offsets.Fields.EncryptedBlock.ToString();

                //Debug.WriteLine("--MessageOffsetSetting--");
                //Debug.WriteLine($"Description=[{oDesc}]");
                //Debug.WriteLine($"Fields=[{oFields}]");
                //Debug.WriteLine($"FieldsPAN=[{ofieldsPAN}]");
                //Debug.WriteLine($"ofieldsExp=[{ofieldsExp}]");
                //Debug.WriteLine($"ofieldsTid=[{ofieldsTid}]");
                //Debug.WriteLine($"ofieldsBlock=[{ofieldsBlock}]");

                string pan = SafeSubstring(rawHex, offsets.Fields.PAN.Offset, offsets.Fields.PAN.Length);
                string expiryDate = SafeSubstring(rawHex, offsets.Fields.ExpiryDate.Offset, offsets.Fields.ExpiryDate.Length);
                string tid = AsciiHexConverter.HexToAscii(SafeSubstring(rawHex, offsets.Fields.TID.Offset, offsets.Fields.TID.Length));
                
                logAction?.Invoke($"[DEBUG] PAN: {pan}\r\n");
                logAction?.Invoke($"[DEBUG] ExpiryDate: {expiryDate}\r\n");
                logAction?.Invoke($"[DEBUG] TID: {tid}\r\n");

                // EncryptedBlock
                int encOffset = rawHex.IndexOf(tid) + 16;
                Debug.WriteLine($"encOffset=[{encOffset}]");

                if (encOffset < 4 || encOffset >= rawHex.Length)
                {
                    logAction?.Invoke("[WARN] EncryptedBlock offset invalid.\r\n");
                    return (pan, expiryDate, tid, "");
                }

                // Read length 2 bytes (4 hex chars) before EncryptedBlock
                string lenHex = SafeSubstring(rawHex, encOffset - 4, 4);
                Debug.WriteLine($"lenHex=[{lenHex}]");

                logAction?.Invoke($"[DEBUG] Encrypted Block Length[lenHex]: {lenHex}\r\n");                
                int blockHexLen = int.Parse(lenHex) * 2;
                Debug.WriteLine($"blockHexLen=[{blockHexLen}]");
                logAction?.Invoke($"[DEBUG] Encrypted Block Length[blockHexLen]: {blockHexLen}\r\n");

                // Ensure we don’t go past rawHex length
                if (blockHexLen > rawHex.Length)
                {
                    logAction?.Invoke("[WARN] EncryptedBlock length exceeds message length. Adjusting length.\r\n");
                    blockHexLen = rawHex.Length - encOffset;
                }

                string encryptedBlock = SafeSubstring(rawHex, encOffset, blockHexLen);
                Debug.WriteLine($"encryptedBlock=[{encryptedBlock}]");

                logAction?.Invoke($"[DEBUG] EncryptedBlock HEX preview (full block): [{encryptedBlock}]\r\n");
                logAction?.Invoke("[INFO] -------- Extraction Result --------\r\n");
                logAction?.Invoke($"PAN: {pan}, Expiry: {expiryDate}, TID: {tid}, EncryptedBlock Length: {encryptedBlock.Length / 2} bytes\r\n");
                
                return (pan, expiryDate, tid, encryptedBlock);
            }
            catch (Exception ex)
            {
                logAction?.Invoke($"[ERROR] ExtractFields failed: {ex.Message}\r\n");
                return ("", "", "", "");
            }
        }

        private static string SafeSubstring(string source, int offset, int length)
        {
            if (string.IsNullOrEmpty(source) || offset >= source.Length) return "";
            if (offset + length > source.Length) length = source.Length - offset;
            return source.Substring(offset, length);
        }
    }
}
