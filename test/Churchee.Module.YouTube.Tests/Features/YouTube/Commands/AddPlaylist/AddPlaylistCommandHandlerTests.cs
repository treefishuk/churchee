using Churchee.Common.Abstractions.Auth;
using Churchee.Common.Storage;
using Churchee.Module.YouTube.Features.YouTube.Commands.AddPlaylist;
using Churchee.Module.YouTube.Helpers;
using Moq;

namespace Churchee.Module.YouTube.Tests.Features.YouTube.Commands.AddPlaylist
{
    public class AddPlaylistCommandHandlerTests
    {
        [Fact]
        public async Task Handle_Stores_Playlists_For_Current_Tenant()
        {
            // Arrange
            var tenantId = Guid.NewGuid();
            var command = new AddPlaylistCommand(
                ["playlist-one", "playlist-two"]);

            var settingStore = new Mock<ISettingStore>();
            settingStore
                .Setup(s => s.AddOrUpdateSetting(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<string>()))
                .Returns(Task.CompletedTask);

            var currentUser = new Mock<ICurrentUser>();
            currentUser
                .Setup(c => c.GetApplicationTenantId())
                .ReturnsAsync(tenantId);

            var handler = new AddPlaylistCommandHandler(
                settingStore.Object,
                currentUser.Object);

            // Act
            var result = await handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.True(result.IsSuccess);

            currentUser.Verify(
                c => c.GetApplicationTenantId(),
                Times.Once);

            settingStore.Verify(
                s => s.AddOrUpdateSetting(
                    SettingKeys.Playlist,
                    tenantId,
                    "YouTube Playlist Id",
                    "playlist-one,playlist-two"),
                Times.Once);
        }

        [Fact]
        public async Task Handle_Returns_Error_When_Playlist_Is_Empty()
        {
            // Arrange
            var tenantId = Guid.NewGuid();
            var command = new AddPlaylistCommand([]);

            var settingStore = new Mock<ISettingStore>();
            settingStore
                .Setup(s => s.AddOrUpdateSetting(
                    It.IsAny<Guid>(),
                    It.IsAny<Guid>(),
                    It.IsAny<string>(),
                    It.IsAny<string>()))
                .Returns(Task.CompletedTask);

            var currentUser = new Mock<ICurrentUser>();
            currentUser
                .Setup(c => c.GetApplicationTenantId())
                .ReturnsAsync(tenantId);

            var handler = new AddPlaylistCommandHandler(
                settingStore.Object,
                currentUser.Object);

            // Act
            var result = await handler.Handle(command, CancellationToken.None);

            // Assert
            Assert.False(result.IsSuccess);
        }
    }
}