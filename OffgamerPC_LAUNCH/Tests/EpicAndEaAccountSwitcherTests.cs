using System.Collections.Generic;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class EpicAndEaAccountSwitcherTests
    {
        private sealed class FakeLauncherLogService : ILauncherLogService
        {
            public event System.Action<string, string>? MessageLogged;

            public string LogFilePath => string.Empty;

            public void Log(string source, string message)
            {
                MessageLogged?.Invoke(source, message);
            }

            public void LogRange(string source, IEnumerable<string> messages)
            {
                foreach (var msg in messages)
                {
                    Log(source, msg);
                }
            }
        }

        [Fact]
        public async Task EpicAccountSwitcherMock_ValidAccountId_ReturnsSuccess()
        {
            var logger = new FakeLauncherLogService();
            var switcher = new EpicAccountSwitcherMock(logger);

            var result = await switcher.SwitchAccountAsync("epic_user_123");

            Assert.True(result.Success);
            Assert.Contains("[EpicMock] Success: Account switched to 'epic_user_123'", result.Logs);
        }

        [Fact]
        public async Task EpicAccountSwitcherMock_EmptyAccountId_ReturnsFailure()
        {
            var logger = new FakeLauncherLogService();
            var switcher = new EpicAccountSwitcherMock(logger);

            var result = await switcher.SwitchAccountAsync("");

            Assert.False(result.Success);
            Assert.Contains("[EpicMock] Failed: Account ID is empty.", result.Logs);
        }

        [Fact]
        public async Task EpicAccountSwitcherMock_FailUser_ReturnsFailure()
        {
            var logger = new FakeLauncherLogService();
            var switcher = new EpicAccountSwitcherMock(logger);

            var result = await switcher.SwitchAccountAsync("fail_user");

            Assert.False(result.Success);
            Assert.Contains("[EpicMock] Failed: Simulated failure for account 'fail_user'", result.Logs);
        }

        [Fact]
        public async Task EaAccountSwitcherMock_ValidAccountId_ReturnsSuccess()
        {
            var logger = new FakeLauncherLogService();
            var switcher = new EaAccountSwitcherMock(logger);

            var result = await switcher.SwitchAccountAsync("ea_user_456");

            Assert.True(result.Success);
            Assert.Contains("[EaMock] Success: Account switched to 'ea_user_456'", result.Logs);
        }
    }
}
