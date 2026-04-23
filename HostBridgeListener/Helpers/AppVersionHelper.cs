using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Reflection;
using System.Deployment.Application;

namespace HostBridgeListener.Helpers
{
    public class AppVersionHelper
    {
        public static string GetPublishVersion()
        {
            try
            {
                if (ApplicationDeployment.IsNetworkDeployed)
                {
                    // ClickOnce publish version
                    return ApplicationDeployment
                        .CurrentDeployment
                        .CurrentVersion
                        .ToString();
                }

                // Fallback for non-ClickOnce runs
                var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
                return assembly.GetName().Version?.ToString() ?? "Unknown Version";
            }
            catch
            {
                return "Unknown Version";
            }
        }

        // Option 2: Get version from published executable file (FileVersion)
        public static string GetFileVersion()
        {
            try
            {
                var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();

                // Use assembly location (safer than Process.MainModule)
                var fileVersion = FileVersionInfo
                    .GetVersionInfo(assembly.Location)
                    .FileVersion;

                return !string.IsNullOrWhiteSpace(fileVersion)
                    ? fileVersion
                    : "Unknown FileVersion";
            }
            catch
            {
                return "Unknown FileVersion";
            }
        }

    }
}
