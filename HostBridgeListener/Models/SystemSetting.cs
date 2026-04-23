using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Models
{
    public class SystemRoot
    {
        public SystemSetting SystemSetting { get; set; }
    }

    public class SystemSetting
    {
        public string Description { get; set; }
        public string RestartTime { get; set; }   // "23:55:00"
        public int AutoStart { get; set; }        // 1 or 0
        public int ExcludeReceipt { get; set; }   // 1 or 0
        public int RefreshMetrics { get; set; }
        public int RefreshProactive { get; set; }
        public SystemLogging Logging { get; set; }
    }

    public class SystemLogging
    {
        public int General { get; set; }
        public int Dump { get; set; }
        public int Receipt { get; set; }
        public int Raw { get; set; }
        public int Decode { get; set; }
        public int Decrypt { get; set; }
    }
}
