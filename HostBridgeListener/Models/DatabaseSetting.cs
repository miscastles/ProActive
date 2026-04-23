using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HostBridgeListener.Models
{
    public class DatabaseRoot
    {
        public DatabaseSetting DatabaseSetting { get; set; }
    }

    public class DatabaseSetting
    {
        public string Description { get; set; }
        public DatabaseConnection Connection { get; set; }
        public PoolSettings PoolSettings { get; set; }
        public DatabaseLogging Logging { get; set; }
    }

    public class DatabaseConnection
    {
        public string Host { get; set; }
        public int Port { get; set; }
        public string Database { get; set; }
        public string Username { get; set; }
        public string Password { get; set; }
        public int ConnectionTimeout { get; set; }
    }

    public class PoolSettings
    {
        public int MinPoolSize { get; set; }
        public int MaxPoolSize { get; set; }        
    }

    public class DatabaseLogging
    {
        public bool EnableQueryLogging { get; set; }
        public bool LogSlowQueries { get; set; }
        public int SlowQueryThresholdMs { get; set; }
    }
}
