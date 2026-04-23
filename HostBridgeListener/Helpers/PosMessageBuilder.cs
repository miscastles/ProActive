using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Helpers
{
    public class PosMessageBuilder
    {
        /// <summary>
        /// Build ISO-like POS response message.
        /// </summary>
        /// <param name="tpdu">TPDU (5 bytes)</param>
        /// <param name="mti">Message Type Indicator (2 bytes)</param>
        /// <param name="fields">Dictionary of field number -> ASCII value</param>
        /// <returns>Byte array of full message with length prefix</returns>
        public static byte[] GetResponse(byte[] tpdu, byte[] mti, Dictionary<int, string> fields)
        {
            // --------------------------
            // Initialize 64-bit bitmap (8 bytes)
            // --------------------------
            byte[] bitmap = new byte[8];

            // --------------------------
            // Collect field byte arrays
            // --------------------------
            List<byte> fieldBytes = new List<byte>();

            foreach (var kvp in fields)
            {
                int bit = kvp.Key;
                string value = kvp.Value;
                byte[] valueBytes = Encoding.ASCII.GetBytes(value);

                // Set the corresponding bit in the bitmap
                int byteIndex = (bit - 1) / 8;
                int bitIndex = 7 - ((bit - 1) % 8); // MSB first
                bitmap[byteIndex] |= (byte)(1 << bitIndex);

                // Append field value bytes
                fieldBytes.AddRange(valueBytes);
            }

            // --------------------------
            // Build message body
            // --------------------------
            byte[] messageBody = tpdu
                .Concat(mti)
                .Concat(bitmap)
                .Concat(fieldBytes)
                .ToArray();

            // --------------------------
            // Prepend message length (2 bytes, big-endian)
            // --------------------------
            ushort length = (ushort)messageBody.Length;
            byte[] lengthBytes = BitConverter.GetBytes(length);
            if (BitConverter.IsLittleEndian)
                Array.Reverse(lengthBytes);

            byte[] fullMessage = lengthBytes.Concat(messageBody).ToArray();
            return fullMessage;
        }
    }
}
