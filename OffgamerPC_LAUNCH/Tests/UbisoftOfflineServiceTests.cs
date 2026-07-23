using System;
using System.Linq;
using OffgamerPC_LAUNCH.UbisoftOffline.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class UbisoftOfflineServiceTests
    {
        private class FakeFirewallService : ISystemFirewallService
        {
            public bool IsRunning { get; set; } = true;
            public bool ProfilesEnabled { get; set; } = true;

            public bool IsFirewallServiceRunning() => IsRunning;
            public bool AreActiveProfilesEnabled() => ProfilesEnabled;
        }

        [Fact]
        public void BuildSnapshot_WhenFirewallIsFullyActive_ExposesFirewallActiveTrue()
        {
            // Arrange
            var fakeFirewall = new FakeFirewallService
            {
                IsRunning = true,
                ProfilesEnabled = true
            };
            using var service = new UbisoftOfflineService(fakeFirewall);

            // Act
            var snapshot = service.GetSnapshot();

            // Assert
            Assert.True(snapshot.FirewallActive);

            var serviceRow = snapshot.Diagnostics.FirstOrDefault(d => d.Component == "Servicio Firewall");
            Assert.NotNull(serviceRow);
            Assert.Equal("OK", serviceRow.Status);
            Assert.Equal("success", serviceRow.Tone);

            var profileRow = snapshot.Diagnostics.FirstOrDefault(d => d.Component == "Perfiles Firewall");
            Assert.NotNull(profileRow);
            Assert.Equal("OK", profileRow.Status);
            Assert.Equal("success", profileRow.Tone);

            var ruleRow = snapshot.StateRows.FirstOrDefault(r => r.Component == "Regla Firewall");
            Assert.NotNull(ruleRow);
        }

        [Fact]
        public void BuildSnapshot_WhenFirewallServiceIsDown_ExposesFirewallActiveFalseAndErrorStatus()
        {
            // Arrange
            var fakeFirewall = new FakeFirewallService
            {
                IsRunning = false,
                ProfilesEnabled = true
            };
            using var service = new UbisoftOfflineService(fakeFirewall);

            // Act
            var snapshot = service.GetSnapshot();

            // Assert
            Assert.False(snapshot.FirewallActive);

            var serviceRow = snapshot.Diagnostics.FirstOrDefault(d => d.Component == "Servicio Firewall");
            Assert.NotNull(serviceRow);
            Assert.Equal("ERROR", serviceRow.Status);
            Assert.Equal("danger", serviceRow.Tone);
        }

        [Fact]
        public void BuildSnapshot_WhenFirewallProfilesAreDisabled_ExposesFirewallActiveFalseAndErrorStatus()
        {
            // Arrange
            var fakeFirewall = new FakeFirewallService
            {
                IsRunning = true,
                ProfilesEnabled = false
            };
            using var service = new UbisoftOfflineService(fakeFirewall);

            // Act
            var snapshot = service.GetSnapshot();

            // Assert
            Assert.False(snapshot.FirewallActive);

            var profileRow = snapshot.Diagnostics.FirstOrDefault(d => d.Component == "Perfiles Firewall");
            Assert.NotNull(profileRow);
            Assert.Equal("ERROR", profileRow.Status);
            Assert.Equal("danger", profileRow.Tone);
        }

        [Fact]
        public void RunDiagnostics_WhenFirewallServiceIsDown_LogsErrorMessage()
        {
            // Arrange
            var fakeFirewall = new FakeFirewallService
            {
                IsRunning = false,
                ProfilesEnabled = true
            };
            using var service = new UbisoftOfflineService(fakeFirewall);

            // Act
            service.RunDiagnostics();
            var snapshot = service.GetSnapshot();

            // Assert
            var logs = snapshot.Logs;
            Assert.Contains(logs, l => l.Level == "ERROR" && l.Message.Contains("MpsSvc"));
        }

        [Fact]
        public void RunDiagnostics_WhenFirewallProfilesAreDisabled_LogsWarningMessage()
        {
            // Arrange
            var fakeFirewall = new FakeFirewallService
            {
                IsRunning = true,
                ProfilesEnabled = false
            };
            using var service = new UbisoftOfflineService(fakeFirewall);

            // Act
            service.RunDiagnostics();
            var snapshot = service.GetSnapshot();

            // Assert
            var logs = snapshot.Logs;
            Assert.Contains(logs, l => l.Level == "WARN" && l.Message.Contains("perfiles activos"));
        }
    }
}
