using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener
{
    public enum FontSizeMode
    {
        Normal,
        DoubleHeight,
        DoubleWidth,
        Double
    }

    public class ReceiptLine
    {
        public StringBuilder Text { get; set; }
        public StringAlignment Align { get; set; }
        public FontSizeMode SizeMode { get; set; }
    }

    public class BitmapParser
    {
        public async Task<string> ParseBitMapMsg(byte[] data, int length)
        {
            return await Task.Run(() =>
            {
                try
                {
                    var sb = new StringBuilder();
                    var lines = new List<string>();
                    var line = new StringBuilder();

                    for (int i = 0; i < length; i++)
                    {
                        byte b = data[i];

                        // Handle line endings
                        if (b == 0x0A || b == 0x0D)
                        {
                            if (line.Length > 0)
                            {
                                lines.Add(line.ToString());
                                line.Clear();
                            }
                            continue;
                        }

                        // Skip non-printable control codes
                        if (b < 0x20 && b != 0x09) // allow tab (0x09)
                            continue;

                        // Printable ASCII
                        if (b >= 0x20 && b <= 0x7E)
                            line.Append((char)b);
                    }

                    // Add last line if needed
                    if (line.Length > 0)
                        lines.Add(line.ToString());

                    // Build text output
                    if (lines.Count == 0)
                        return "⚠️ No readable text found in receipt data.";

                    string readableText = string.Join(Environment.NewLine, lines);

                    // 🔹 Save text file
                    string txtPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                        $"receipt_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
                    File.WriteAllText(txtPath, readableText, Encoding.UTF8);

                    // 🔹 Generate simple BMP preview (optional)
                    int imgWidth = 600;
                    int lineHeight = 24;
                    int margin = 10;
                    int imgHeight = Math.Max(200, (lines.Count * lineHeight) + (margin * 2));

                    using (var bmp = new Bitmap(imgWidth, imgHeight))
                    using (var g = Graphics.FromImage(bmp))
                    using (var brush = new SolidBrush(Color.Black))
                    using (var font = new Font("Consolas", 14))
                    {
                        g.Clear(Color.White);
                        int y = margin;
                        foreach (string ln in lines)
                        {
                            g.DrawString(ln, font, brush, new PointF(margin, y));
                            y += lineHeight;
                        }

                        string bmpPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
                            $"receipt_{DateTime.Now:yyyyMMdd_HHmmss}.bmp");
                        bmp.Save(bmpPath, ImageFormat.Bmp);

                        return $"✅ Receipt saved:\nText: {txtPath}\nImage: {bmpPath}";
                    }
                }
                catch (Exception ex)
                {
                    return $"❌ Error converting receipt to text/BMP: {ex.Message}";
                }
            });
        }

    }
}
