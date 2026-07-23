using System;
using OffgamerPC_LAUNCH.UbisoftOffline.Services;
using Xunit;
using Xunit.Abstractions;

namespace OffgamerPC_LAUNCH.Tests
{
    public class SystemFirewallServiceRealTests
    {
        private readonly ITestOutputHelper _output;

        public SystemFirewallServiceRealTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void Test_RealSystemFirewallService()
        {
            var service = new SystemFirewallService();
            bool running = service.IsFirewallServiceRunning();
            bool enabled = service.AreActiveProfilesEnabled();

            _output.WriteLine($"IsFirewallServiceRunning: {running}");
            _output.WriteLine($"AreActiveProfilesEnabled: {enabled}");

            // Verify they both run without throwing exceptions
            Assert.True(running, "Firewall service should be running on the test host.");
            Assert.True(enabled, "Firewall active profiles should be enabled on the test host.");
        }
    }
}
