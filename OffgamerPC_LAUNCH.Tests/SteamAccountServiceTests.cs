using System.Collections.Generic;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class SteamAccountServiceTests
    {
        private class FakeLoginUsersStore : ISteamLoginUsersStore
        {
            public async System.Threading.Tasks.Task<IReadOnlyList<SteamLoginUserEntry>> GetUsersAsync(string steamPath, System.Action<string>? log = null)
            {
                return await System.Threading.Tasks.Task.Run(() => GetUsers(steamPath, log));
            }

            public IReadOnlyList<SteamLoginUserEntry> GetUsers(string steamPath, System.Action<string>? log = null)
            {
                return new List<SteamLoginUserEntry>
                {
                    new SteamLoginUserEntry { SteamId = "123", AccountName = "test_user", MostRecent = true, RememberPassword = true }
                };
            }

            public async System.Threading.Tasks.Task<SteamLoginUserEntry?> GetUserAsync(string steamPath, string steamId, System.Action<string>? log = null)
            {
                return await System.Threading.Tasks.Task.Run(() => GetUser(steamPath, steamId, log));
            }

            public SteamLoginUserEntry? GetUser(string steamPath, string steamId, System.Action<string>? log = null) => null;
            public bool TryPrepareUserForSwitch(string steamPath, string targetSteamId, bool offline, System.Action<string> log, out SteamLoginUserEntry? preparedUser) { preparedUser = null; return false; }
            public bool TryPrepareForManualLogin(string steamPath, System.Action<string> log) => false;
            public bool TryRepairPrimaryFromBackup(string steamPath, System.Action<string> log) => false;
            public bool TryRemoveUser(string steamPath, string targetSteamId, System.Action<string> log, out SteamLoginUserEntry? removedUser) { removedUser = null; return false; }
        }

        private class FakeRegistryReader : ISteamRegistryReader
        {
            public string AutoLoginUser { get; set; } = string.Empty;
            public string GetAutoLoginUser() => AutoLoginUser;
        }

        [Fact]
        public void GetAccounts_ReturnsAccounts_CorrectlyFlagsCurrentAccount()
        {
            // Arrange
            var store = new FakeLoginUsersStore();
            var registry = new FakeRegistryReader { AutoLoginUser = "test_user" };
            var service = new SteamAccountService(store, registry);

            // Act
            var accounts = service.GetAccounts("dummy_path");

            // Assert
            Assert.Single(accounts);
            Assert.True(accounts[0].IsCurrentAccount);
        }
    }
}
