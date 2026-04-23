using System.Collections.Concurrent;
using HostBridgeListener.Models;

namespace HostBridgeListener.Core
{
    public class MessagePipeline
    {
        // Thread-safe shared queue
        public static ConcurrentQueue<PosMessage> Queue = new ConcurrentQueue<PosMessage>();

        // Controls whether workers keep running
        public static bool IsRunning = false;
    }
}
