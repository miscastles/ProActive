using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Services
{
    public class PosProcessor
    {
        //public static async Task ProcessAsync(PosMessage msg)
        //{
        //    // 1️⃣ Parse ISO
        //    var parsed = IsoParserService.Parse(msg.ISOMessage);

        //    // 2️⃣ Save to DB
        //    await DatabaseService.SaveAsync(parsed);

        //    // 3️⃣ Generate receipt
        //    var receipt = ReceiptService.Generate(parsed);

        //    // 4️⃣ Send response
        //    await PosResponseService.SendAsync(msg.IP, msg.Port, receipt);
        //}
    }
}
