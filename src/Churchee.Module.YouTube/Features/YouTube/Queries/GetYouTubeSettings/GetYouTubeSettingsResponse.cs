namespace Churchee.Module.YouTube.Features.YouTube.Queries
{
    public class GetYouTubeSettingsResponse
    {
        public GetYouTubeSettingsResponse(string handle, string nameForContent, DateTime? lastRun, string playlistIds)
        {
            Handle = handle;
            NameForContent = nameForContent;
            LastRun = lastRun;
            PlaylistIds = playlistIds;
        }

        public string Handle { get; private set; }

        public string NameForContent { get; private set; }

        public DateTime? LastRun { get; private set; }

        public string PlaylistIds { get; set; }

    }
}
