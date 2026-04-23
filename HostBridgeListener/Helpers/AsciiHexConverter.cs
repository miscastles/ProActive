using System;
using System.Text;

public static class AsciiHexConverter
{
    // Convert ASCII string to Hex string
    public static string AsciiToHex(string ascii)
    {
        if (string.IsNullOrEmpty(ascii))
            return string.Empty;

        StringBuilder hex = new StringBuilder();
        foreach (char c in ascii)
            hex.AppendFormat("{0:X2}", (int)c);

        return hex.ToString();
    }

    // Convert Hex string back to ASCII string
    public static string HexToAscii(string hex)
    {
        if (string.IsNullOrEmpty(hex))
            return string.Empty;

        // Remove any spaces if present
        hex = hex.Replace(" ", "");

        // Ensure even length
        if (hex.Length % 2 != 0)
            throw new ArgumentException("Hex string must have an even length.");

        StringBuilder ascii = new StringBuilder();
        for (int i = 0; i < hex.Length; i += 2)
        {
            string hexChar = hex.Substring(i, 2);
            int value = Convert.ToInt32(hexChar, 16);
            ascii.Append((char)value);
        }

        return ascii.ToString();
    }
}
