using Churchee.Common.Abstractions.Auth;
using Churchee.Common.ResponseTypes;
using Churchee.Common.Storage;
using Churchee.CQRS.Abstractions;
using Churchee.Module.YouTube.Helpers;

namespace Churchee.Module.YouTube.Features.YouTube.Commands.AddPlaylist
{
    public class AddPlaylistCommandHandler : IRequestHandler<AddPlaylistCommand, CommandResponse>
    {
        private readonly ISettingStore _settingStore;
        private readonly ICurrentUser _currentUser;

        public AddPlaylistCommandHandler(ISettingStore settingStore, ICurrentUser currentUser)
        {
            _settingStore = settingStore;
            _currentUser = currentUser;
        }

        public async Task<CommandResponse> Handle(AddPlaylistCommand request, CancellationToken cancellationToken)
        {
            var response = new CommandResponse();

            if (string.IsNullOrWhiteSpace(request?.Playlists))
            {
                response.AddError("Playlists cannot be empty.", nameof(request.Playlists));

                return response;
            }

            var applicationTenantId = await _currentUser.GetApplicationTenantId();

            await _settingStore.AddOrUpdateSetting(SettingKeys.Playlist, applicationTenantId, "YouTube Playlist Id", request.Playlists);

            return response;
        }
    }
}
