using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace OffgamerPC_LAUNCH.UbisoftOffline.Services
{
    /// <summary>
    /// Implementacion de ISystemFirewallService usando P/Invoke de Win32 y COM.
    /// </summary>
    public class SystemFirewallService : ISystemFirewallService
    {
        [DllImport("advapi32.dll", EntryPoint = "OpenSCManagerW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string? lpMachineName, string? lpDatabaseName, uint dwDesiredAccess);

        [DllImport("advapi32.dll", EntryPoint = "OpenServiceW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenService(IntPtr hSCManager, string lpServiceName, uint dwDesiredAccess);

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_STATUS
        {
            public uint dwServiceType;
            public uint dwCurrentState;
            public uint dwControlsAccepted;
            public uint dwWin32ExitCode;
            public uint dwServiceSpecificExitCode;
            public uint dwCheckPoint;
            public uint dwWaitHint;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool QueryServiceStatus(IntPtr hService, ref SERVICE_STATUS lpServiceStatus);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseServiceHandle(IntPtr hSCObject);

        private const uint SC_MANAGER_CONNECT = 0x0001;
        private const uint SERVICE_QUERY_STATUS = 0x0004;
        private const uint SERVICE_RUNNING = 0x00000004;

        /// <summary>
        /// Determina si el servicio del Firewall de Windows ('MpsSvc') esta en ejecucion usando advapi32.dll.
        /// </summary>
        public bool IsFirewallServiceRunning()
        {
            IntPtr scManager = IntPtr.Zero;
            IntPtr service = IntPtr.Zero;
            try
            {
                scManager = OpenSCManager(null, null, SC_MANAGER_CONNECT);
                if (scManager == IntPtr.Zero)
                {
                    return false;
                }

                service = OpenService(scManager, "MpsSvc", SERVICE_QUERY_STATUS);
                if (service == IntPtr.Zero)
                {
                    return false;
                }

                SERVICE_STATUS status = new SERVICE_STATUS();
                if (QueryServiceStatus(service, ref status))
                {
                    return status.dwCurrentState == SERVICE_RUNNING;
                }
            }
            catch
            {
                // Ignorar y retornar false
            }
            finally
            {
                if (service != IntPtr.Zero)
                {
                    CloseServiceHandle(service);
                }
                if (scManager != IntPtr.Zero)
                {
                    CloseServiceHandle(scManager);
                }
            }
            return false;
        }

        /// <summary>
        /// Determina si los perfiles de firewall activos estan habilitados usando COM reflection (HNetCfg.FwPolicy2).
        /// </summary>
        public bool AreActiveProfilesEnabled()
        {
            Type? fwPolicy2Type = null;
            object? fwPolicy2 = null;
            try
            {
                fwPolicy2Type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
                if (fwPolicy2Type == null)
                {
                    return false;
                }

                fwPolicy2 = Activator.CreateInstance(fwPolicy2Type);
                if (fwPolicy2 == null)
                {
                    return false;
                }

                var currentProfilesObj = fwPolicy2Type.InvokeMember(
                    "CurrentProfileTypes",
                    BindingFlags.GetProperty,
                    null,
                    fwPolicy2,
                    null);
                int currentProfiles = currentProfilesObj is int cpVal ? cpVal : 0;

                // Perfiles de Firewall COM:
                // NET_FW_PROFILE2_DOMAIN = 1
                // NET_FW_PROFILE2_PRIVATE = 2
                // NET_FW_PROFILE2_PUBLIC = 4
                int[] profileTypes = { 1, 2, 4 };
                bool hasActiveProfile = false;

                foreach (int profileType in profileTypes)
                {
                    if ((currentProfiles & profileType) != 0)
                    {
                        hasActiveProfile = true;
                        var isEnabledObj = fwPolicy2Type.InvokeMember(
                            "FirewallEnabled",
                            BindingFlags.GetProperty,
                            null,
                            fwPolicy2,
                            new object[] { profileType });
                        bool isEnabled = isEnabledObj is bool ieVal && ieVal;

                        if (!isEnabled)
                        {
                            return false;
                        }
                    }
                }

                return hasActiveProfile;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (fwPolicy2 != null && Marshal.IsComObject(fwPolicy2))
                {
                    Marshal.ReleaseComObject(fwPolicy2);
                }
            }
        }
    }
}
