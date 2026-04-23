using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HostBridgeListener.Helpers
{
    public class Iso8583Message
    {
        public class IsoField
        {
            public int FieldNumber { get; set; }
            public string Value { get; set; }
            public int StartOffset { get; set; }  // offset in hex chars
            public int Length { get; set; }       // length in hex chars

            public override string ToString()
            {
                return $"F{FieldNumber,-3} | Offset: {StartOffset,5} | Len: {Length,4} | Value: {Value}";
            }
        }

        public string TPDU { get; private set; }
        public string MTI { get; private set; }
        public string BitmapPrimary { get; private set; }
        public string BitmapSecondary { get; private set; }
        public Dictionary<int, IsoField> Fields { get; private set; } = new Dictionary<int, IsoField>();

        // Key fields for easy access
        public string PAN => GetFieldValue(2);
        public string ProcessingCode => GetFieldValue(3);
        public string Amount => GetFieldValue(4);
        public string TransmissionDateTime => GetFieldValue(7);
        public string STAN => GetFieldValue(11);
        public string LocalTime => GetFieldValue(12);
        public string LocalDate => GetFieldValue(13);
        public string ExpiryDate => GetFieldValue(14);
        public string RetrievalRef => GetFieldValue(37);
        public string TerminalID => GetFieldValue(41);
        public string MerchantID => GetFieldValue(42);
        public string AdditionalData => GetFieldValue(48);

        public void Parse(string hexData)
        {
            if (string.IsNullOrEmpty(hexData))
                throw new ArgumentException("Input hex string is empty.");

            int index = 0;

            // --- Skip the 2-byte length header if present ---            
            if (hexData.Length >= 4)
            {
                string lenHeader = hexData.Substring(0, 4); // first 2 bytes
                int msgLen = 0;

                try
                {
                    // Try as HEX first
                    if (int.TryParse(lenHeader, System.Globalization.NumberStyles.HexNumber, null, out msgLen))
                    {
                        // Heuristic: if length is larger than remaining data, assume BCD
                        if (msgLen * 2 > hexData.Length - 4)
                        {
                            msgLen = int.Parse(lenHeader); // treat as BCD
                            Console.WriteLine($"[DEBUG] Length Header assumed BCD: {lenHeader} => {msgLen}");
                        }
                        else
                        {
                            Console.WriteLine($"[DEBUG] Length Header assumed HEX: {lenHeader} => {msgLen}");
                        }
                    }
                }
                catch
                {
                    // fallback BCD
                    msgLen = int.Parse(lenHeader);
                    Console.WriteLine($"[DEBUG] Length Header fallback BCD: {lenHeader} => {msgLen}");
                }

                index += 4; // skip the length header
            }

            // TPDU (6 bytes = 12 hex chars)
            TPDU = hexData.Substring(index, 12);
            index += 12;

            // MTI (2 bytes = 4 hex chars)
            MTI = hexData.Substring(index, 4);
            index += 4;

            // Primary bitmap (8 bytes = 16 hex chars)
            BitmapPrimary = hexData.Substring(index, 16);
            index += 16;

            // Secondary bitmap check
            bool hasSecondary = (Convert.ToUInt64(BitmapPrimary.Substring(0, 2), 16) & 0x80) != 0;
            if (hasSecondary)
            {
                BitmapSecondary = hexData.Substring(index, 16);
                index += 16;
            }

            string bitmapBin = HexToBinary(BitmapPrimary) + (BitmapSecondary != null ? HexToBinary(BitmapSecondary) : "");
            Fields.Clear();

            // --- Parse known fields ---
            for (int i = 1; i <= bitmapBin.Length; i++)
            {
                if (bitmapBin[i - 1] == '1')
                {
                    int startOffset = index;
                    switch (i)
                    {
                        case 2: // PAN LLVAR
                            int panLen = int.Parse(HexToAscii(hexData.Substring(index, 2)));
                            index += 2;
                            string panHex = hexData.Substring(index, panLen * 2);
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = startOffset, Length = 2 + panLen * 2, Value = HexToAscii(panHex) };
                            index += panLen * 2;
                            break;

                        case 3: // Processing Code (6 bytes)
                        case 4: // Amount (6 bytes)
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = index, Length = 12, Value = hexData.Substring(index, 12) };
                            index += 12;
                            break;

                        case 7: // Transmission DateTime (5 bytes)
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = index, Length = 10, Value = hexData.Substring(index, 10) };
                            index += 10;
                            break;

                        case 11: // STAN (3 bytes)
                        case 12: // LocalTime (3 bytes)
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = index, Length = 6, Value = hexData.Substring(index, 6) };
                            index += 6;
                            break;

                        case 13: // LocalDate
                        case 14: // ExpiryDate
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = index, Length = 4, Value = hexData.Substring(index, 4) };
                            index += 4;
                            break;

                        case 37: // Retrieval Reference Number (12 bytes)
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = index, Length = 24, Value = hexData.Substring(index, 24) };
                            index += 24;
                            break;

                        case 41: // Terminal ID (8 bytes)
                            string tidHex = hexData.Substring(index, 16);
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = index, Length = 16, Value = HexToAscii(tidHex) };
                            index += 16;
                            break;

                        case 42: // Merchant ID (15 bytes)
                            string midHex = hexData.Substring(index, 30);
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = index, Length = 30, Value = HexToAscii(midHex) };
                            index += 30;
                            break;

                        case 48: // Additional Data LLVAR
                            int addLen = int.Parse(HexToAscii(hexData.Substring(index, 2)));
                            index += 2;
                            string addHex = hexData.Substring(index, addLen * 2);
                            Fields[i] = new IsoField { FieldNumber = i, StartOffset = startOffset, Length = 2 + addLen * 2, Value = HexToAscii(addHex) };
                            index += addLen * 2;
                            break;

                        default:
                            // Skip unknown fields gracefully (do not add zero-length)
                            break;
                    }
                }
            }
        }

        public string GetFieldValue(int fieldNumber)
        {
            return Fields.TryGetValue(fieldNumber, out IsoField f) ? f.Value : null;
        }

        public int GetFieldOffset(int fieldNumber)
        {
            return Fields.TryGetValue(fieldNumber, out IsoField f) ? f.StartOffset : -1;
        }

        private static string HexToAscii(string hex)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < hex.Length; i += 2)
                sb.Append((char)Convert.ToByte(hex.Substring(i, 2), 16));
            return sb.ToString();
        }

        private static string HexToBinary(string hex)
        {
            var sb = new StringBuilder();
            foreach (char c in hex)
                sb.Append(Convert.ToString(Convert.ToInt32(c.ToString(), 16), 2).PadLeft(4, '0'));
            return sb.ToString();
        }

        // --- Enhanced DumpFields: only show fields actually parsed ---
        public string DumpFields(string bitmapHex = null)
        {
            string bitmapToUse = bitmapHex ?? (BitmapPrimary + (BitmapSecondary ?? ""));
            if (string.IsNullOrEmpty(bitmapToUse))
                return "(no bitmap or fields parsed)";

            string bitmapBin = HexToBinary(bitmapToUse);
            var sb = new StringBuilder();
            sb.AppendLine("Fields Present According to Bitmap:");
            sb.AppendLine("---------------------------------");

            for (int i = 1; i <= bitmapBin.Length; i++)
            {
                if (bitmapBin[i - 1] == '1')
                {
                    if (Fields.TryGetValue(i, out IsoField f))
                        sb.AppendLine(f.ToString());
                    else
                        sb.AppendLine($"F{i} | (present in bitmap, not parsed)");
                }
            }

            return sb.ToString();
        }
        
    }
}
