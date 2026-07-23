using System.Collections.Generic;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;

namespace OffgamerPC_LAUNCH.Tests
{
    public class SteamAccountServiceTests
    {
        private sealed class FakeLoginUsersStore : ISteamLoginUsersStore
        {
            public Task<IReadOnlyList<SteamLoginUserEntry>> GetUsersAsync(string steamPath, Action<string>? log = null)
            {
                return Task.FromResult(GetUsers(steamPath, log));
            }

            public IReadOnlyList<SteamLoginUserEntry> GetUsers(string steamPath, Action<string>? log = null)
            {
                return new List<SteamLoginUserEntry>
                {
                    new()
                    {
                        SteamId = "76561197960265729",
                        AccountName = "test_user",
                        MostRecent = true,
                        RememberPassword = true,
                        AllowAutoLogin = true
                    }
                };
            }

            public Task<SteamLoginUserEntry?> GetUserAsync(string steamPath, string steamId, Action<string>? log = null)
            {
                return Task.FromResult(GetUser(steamPath, steamId, log));
            }

            public SteamLoginUserEntry? GetUser(string steamPath, string steamId, Action<string>? log = null)
            {
                return GetUsers(steamPath, log).FirstOrDefault(user => user.SteamId == steamId);
            }

            public bool TryPrepareUserForSwitch(
                string steamPath,
                string steamId,
                bool offline,
                Action<string> log,
                out SteamLoginUserEntry? updatedUser)
            {
                updatedUser = GetUser(steamPath, steamId, log);
                return updatedUser != null;
            }

            public bool TryPrepareForManualLogin(string steamPath, Action<string> log)
            {
                log("manual login prepared");
                return true;
            }

            public bool TryRemoveUser(string steamPath, string steamId, Action<string> log, out SteamLoginUserEntry? removedUser)
            {
                removedUser = GetUser(steamPath, steamId, log);
                return removedUser != null;
            }

            public bool TryRepairPrimaryFromBackup(string steamPath, Action<string> log)
            {
                log("backup repaired");
                return true;
            }
        }

        private sealed class FakeRegistryReader : ISteamRegistryReader
        {
            public string AutoLoginUser { get; set; } = string.Empty;
            public string GetAutoLoginUser() => AutoLoginUser;
        }

        [Fact]
        public void GetAccounts_ReturnsAccounts_CorrectlyFlagsCurrentAccount()
        {
            var store = new FakeLoginUsersStore();
            var registry = new FakeRegistryReader { AutoLoginUser = "test_user" };
            var service = new SteamAccountService(store, registry);

            var accounts = service.GetAccounts("dummy_path");

            Assert.Single(accounts);
            Assert.True(accounts[0].IsCurrentAccount);
            Assert.False(accounts[0].RequiresManualLogin);
        }
    }
}
