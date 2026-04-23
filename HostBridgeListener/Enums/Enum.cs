using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Enums
{
    public class Enum
    {
        public static class MasterKey
        {
            public const string SW_HW = "0000";
            public const string REPORT = "3456";
        }

        public static class MessageType
        {
            public const string SOFTWARE = "Software";
            public const string HARDWARE = "Hardware";
            public const string REPORT = "Report";
        }

        public static class MessageErrorType
        {
            public const string SOFTWARE_ERROR = "SOFTWARE ERROR";
            public const string HARDWARE_ERROR = "HARDWARE ERROR";
            public const string REPORT_ERROR = "FULL TESTING REPORTS";
        }

        public static class MessageIDType
        {
            public const int SOFTWARE = 1;
            public const int HARDWARE = 2;
            public const int REPORT = 3;
        }

        public static class LogType
        {
            public const int GATEWAY = 1;
            public const int RAW = 2;
            public const int PROCESSED = 3;
            public const int ERROR = 4;
            public const int BADMESSAGE = 5;
            public const int PERFORMANCE = 6;
        }

    }
}
