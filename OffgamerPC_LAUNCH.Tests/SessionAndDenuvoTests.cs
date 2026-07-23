using System;
using System.Collections.Generic;
using OffgamerPC_LAUNCH.Models;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class SessionAndDenuvoTests
    {
        private class FakeLoginUsersStore : ISteamLoginUsersStore
        {
            public List<SteamLoginUserEntry> Users { get; set; } = new();

            public async System.Threading.Tasks.Task<IReadOnlyList<SteamLoginUserEntry>> GetUsersAsync(string steamPath, System.Action<string>? log = null)
            {
                return await System.Threading.Tasks.Task.Run(() => GetUsers(steamPath, log));
            }

            public IReadOnlyList<SteamLoginUserEntry> GetUsers(string steamPath, System.Action<string>? log = null)
            {
                return Users;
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
        public void SteamAccountService_ExposesSessionStatusCorrectly()
        {
            // Arrange
            var store = new FakeLoginUsersStore
            {
                Users = new List<SteamLoginUserEntry>
                {
                    new SteamLoginUserEntry { SteamId = "111", AccountName = "remembered_user", RememberPassword = true },
                    new SteamLoginUserEntry { SteamId = "222", AccountName = "forgotten_user", RememberPassword = false }
                }
            };
            var registry = new FakeRegistryReader();
            var service = new SteamAccountService(store, registry);

            // Act
            var accounts = service.GetAccounts("dummy_path");

            // Assert
            Assert.Equal(2, accounts.Count);
            
            var account1 = accounts[0];
            Assert.Equal("111", account1.SteamId);
            Assert.True(account1.RememberPassword);
            Assert.False(account1.IsSessionExpired);

            var account2 = accounts[1];
            Assert.Equal("222", account2.SteamId);
            Assert.False(account2.RememberPassword);
            Assert.True(account2.IsSessionExpired);
        }

        [Fact]
        public void LauncherSettingsNormalize_CleansUpExpiredCooldowns()
        {
            // Arrange
            var now = DateTime.Now;
            var settings = new LauncherSettingsModel
            {
                DenuvoCooldowns = new Dictionary<string, DateTime>
                {
                    { "user1_game1", now.AddMinutes(5) },    // Active
                    { "user1_game2", now.AddMinutes(-5) }    // Expired
                }
            };

            // Act
            var service = new LauncherSettingsService();
            var saved = service.Save(settings);

            // Assert
            Assert.True(saved.DenuvoCooldowns.ContainsKey("user1_game1"));
            Assert.False(saved.DenuvoCooldowns.ContainsKey("user1_game2"));
        }
    }
}
