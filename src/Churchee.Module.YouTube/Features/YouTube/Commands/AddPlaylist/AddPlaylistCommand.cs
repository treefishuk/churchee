using Churchee.Common.ResponseTypes;
using Churchee.CQRS.Abstractions;

namespace Churchee.Module.YouTube.Features.YouTube.Commands.AddPlaylist
{
    public class AddPlaylistCommand : IRequest<CommandResponse>
    {
        public AddPlaylistCommand(IEnumerable<string> playlistIds)
        {
            Playlists = string.Join(',', playlistIds);
        }

        public string Playlists { get; set; }
    }
}
