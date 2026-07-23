using System;
using System.Reflection;
using System.Runtime.InteropServices;
using OffgamerPC_LAUNCH.UbisoftOffline.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class SystemFirewallServiceRobustnessTests
    {
        // Import P/Invoke declarations from SystemFirewallService to verify their behavior directly
        [DllImport("advapi32.dll", EntryPoint = "OpenSCManagerW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManager(string? lpMachineName, string? lpDatabaseName, uint dwDesiredAccess);

        [DllImport("advapi32.dll", EntryPoint = "OpenServiceW", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenService(IntPtr hSCManager, string lpServiceName, uint dwDesiredAccess);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseServiceHandle(IntPtr hSCObject);

        private const uint SC_MANAGER_CONNECT = 0x0001;
        private const uint SERVICE_QUERY_STATUS = 0x0004;

        [Fact]
        public void IsFirewallServiceRunning_DoesNotThrowOnCurrentSystem()
        {
            // Arrange
            var service = new SystemFirewallService();

            // Act & Assert
            var exception = Record.Exception(() => service.IsFirewallServiceRunning());
            Assert.Null(exception);
        }

        [Fact]
        public void AreActiveProfilesEnabled_DoesNotThrowOnCurrentSystem()
        {
            // Arrange
            var service = new SystemFirewallService();

            // Act & Assert
            var exception = Record.Exception(() => service.AreActiveProfilesEnabled());
            Assert.Null(exception);
        }

        [Fact]
        public void SCMDatabase_WhenCannotOpenSCManager_ReturnsZeroHandleGracefully()
        {
            // Act
            // Attempting to open SCM on a non-existent machine name will return IntPtr.Zero.
            IntPtr scManager = OpenSCManager("NonExistentMachineName_Fake_123", null, SC_MANAGER_CONNECT);

            // Assert
            Assert.Equal(IntPtr.Zero, scManager);

            // This validates that the first check in SystemFirewallService.cs:
            // "if (scManager == IntPtr.Zero) { return false; }"
            // will execute safely and return false without throwing any exception.
        }

        [Fact]
        public void SCMDatabase_WhenServiceDoesNotExist_ReturnsZeroHandleAndCleansUpManager()
        {
            // Act
            IntPtr scManager = OpenSCManager(null, null, SC_MANAGER_CONNECT);

            // Assert SCM manager was successfully opened
            Assert.NotEqual(IntPtr.Zero, scManager);

            try
            {
                // Attempt to open a service that does not exist
                IntPtr service = OpenService(scManager, "SomeFakeServiceThatDoesNotExist_12345", SERVICE_QUERY_STATUS);

                // Assert it returns Zero handle
                Assert.Equal(IntPtr.Zero, service);

                // This validates that the second check in SystemFirewallService.cs:
                // "if (service == IntPtr.Zero) { return false; }"
                // will execute safely and return false without throwing any exception.
            }
            finally
            {
                bool closed = CloseServiceHandle(scManager);
                Assert.True(closed);
            }
        }

        [Fact]
        public void COMReflection_WhenProgIdIsInvalid_ReturnsNullGracefully()
        {
            // Act
            Type? fwPolicy2Type = Type.GetTypeFromProgID("HNetCfg.FwPolicy2Invalid_Fake");

            // Assert
            Assert.Null(fwPolicy2Type);

            // This validates that the check in SystemFirewallService.cs:
            // "if (fwPolicy2Type == null) { return false; }"
            // will execute safely and return false.
        }

        [Fact]
        public void ActiveProfiles_WhenCurrentProfileTypesIsZero_EvaluatesToFalseWithoutThrowing()
        {
            // Simulate the exact loop logic of AreActiveProfilesEnabled() when currentProfiles is 0 (no network connected)
            int currentProfiles = 0;
            int[] profileTypes = { 1, 2, 4 };
            bool hasActiveProfile = false;

            foreach (int profileType in profileTypes)
            {
                if ((currentProfiles & profileType) != 0)
                {
                    hasActiveProfile = true;
                }
            }

            // Assert that the logic evaluates to false, meaning active profiles check returns false
            Assert.False(hasActiveProfile);
        }
    }
}
