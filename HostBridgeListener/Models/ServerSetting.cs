using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Models
{
    public class ServerRoot
    {
        public ServerSetting ServerSetting { get; set; }
    }

    public class ServerSetting
    {
        public string IP { get; set; }
        public int Port { get; set; }   // recommended as int
        public string BaseUrl { get; set; }
        public string EndPoint { get; set; }
    }
}
