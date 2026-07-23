using System.IO;
using System.Linq;
using OffgamerPC_LAUNCH.Services;
using Xunit;

namespace OffgamerPC_LAUNCH.Tests
{
    public class SteamLoginUsersStoreTests
    {
        [Fact]
        public void GetUsers_ReturnsEmptyList_WhenNoFileExists()
        {
            // Arrange
            var tempPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(tempPath);
            var configPath = Path.Combine(tempPath, "config");
            Directory.CreateDirectory(configPath);
            
            var store = new SteamLoginUsersStore();

            // Act
            var users = store.GetUsers(tempPath);

            // Assert
            Assert.Empty(users);

            // Cleanup
            Directory.Delete(tempPath, true);
        }

        [Fact]
        public void GetUsers_ParsesVdfCorrectly()
        {
            // Arrange
            var tempPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(tempPath);
            var configPath = Path.Combine(tempPath, "config");
            Directory.CreateDirectory(configPath);

            var vdfContent = @"
""users""
{
    ""123456789""
    {
        ""AccountName""        ""user1""
        ""PersonaName""        ""Player 1""
        ""RememberPassword""   ""1""
        ""MostRecent""         ""1""
    }
}";
            File.WriteAllText(Path.Combine(configPath, "loginusers.vdf"), vdfContent);
            var store = new SteamLoginUsersStore();

            // Act
            var users = store.GetUsers(tempPath);

            // Assert
            Assert.Single(users);
            var user = users.First();
            Assert.Equal("123456789", user.SteamId);
            Assert.Equal("user1", user.AccountName);
            Assert.Equal("Player 1", user.PersonaName);
            Assert.True(user.RememberPassword);
            Assert.True(user.MostRecent);

            // Cleanup
            Directory.Delete(tempPath, true);
        }
    }
}
