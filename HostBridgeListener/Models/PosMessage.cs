using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Models
{
    public class PosMessage
    {
        public string IP { get; set; }
        public int Port { get; set; }
        public string ISOMessage { get; set; }
        public string CorrelationId { get; set; }
        public DateTime ReceivedAt { get; set; }
    }
}
