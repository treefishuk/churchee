using Churchee.Common.Storage;
using Churchee.Module.Site.Entities;
using Churchee.Module.Site.Specifications;
using Churchee.Module.Tokens.Entities;
using Churchee.Module.Tokens.Specifications;
using Churchee.Module.Videos.Entities;
using Churchee.Module.Videos.Helpers;
using Churchee.Module.YouTube.Exceptions;
using Churchee.Module.YouTube.Features.YouTube.Commands.EnableYouTubeSync;
using Churchee.Module.YouTube.Helpers;
using System.Net;
using System.Text.Json;

namespace Churchee.Module.YouTube.Jobs
{
    public abstract class SyncYouTubeVideosJobBase
    {
        private readonly ISettingStore _settingStore;
        private readonly IDataStore _dataStore;
        private readonly IHttpClientFactory _httpClientFactory;

        protected SyncYouTubeVideosJobBase(ISettingStore settingStore, IDataStore dataStore, IHttpClientFactory httpClientFactory)
        {
            _settingStore = settingStore;
            _dataStore = dataStore;
            _httpClientFactory = httpClientFactory;
        }

        protected async Task SyncVideos(Guid applicationTenantId, int videoCount, CancellationToken cancellationToken)
        {
            string channelId = await _settingStore.GetSettingValue(SettingKeys.ChannelId, applicationTenantId);

            string playlistSetting = await _settingStore.GetSettingValue(SettingKeys.Playlist, applicationTenantId);

            if (string.IsNullOrEmpty(playlistSetting))
            {
                return;
            }

            string[] playlistIds = playlistSetting
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            foreach (string playlistId in playlistIds)
            {
                using var httpClient = await SyncVideoPlaylist(applicationTenantId, videoCount, channelId, playlistId, cancellationToken);
            }
        }

        private async Task<HttpClient> SyncVideoPlaylist(Guid applicationTenantId, int videoCount, string channelId, string playlistId, CancellationToken cancellationToken)
        {
            string videosPath = await _settingStore.GetSettingValue(SettingKeys.VideosPageName, applicationTenantId);

            var tokenRepo = _dataStore.GetRepository<Token>();

            string apiKey = await tokenRepo.FirstOrDefaultAsync(new GetTokenByKeySpecification(SettingKeys.ApiKeyToken, applicationTenantId), s => s.Value, cancellationToken);

            string getVideosUrl = $"https://www.googleapis.com/youtube/v3/playlistItems?part=snippet&playlistId={playlistId}&order=date&type=video&maxResults={videoCount}&key={apiKey}";

            var httpClient = _httpClientFactory.CreateClient();

            var response = await httpClient.GetAsync(getVideosUrl, cancellationToken);

            string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new YouTubeSyncException($"Status code: {response.StatusCode}, body: {responseBody}");
            }

            GetYouTubeVideosApiResponse deserializedResponse;

            try
            {
                deserializedResponse = JsonSerializer.Deserialize<GetYouTubeVideosApiResponse>(responseBody) ?? throw new YouTubeSyncException("Failed to deserialize YouTube API response");
            }
            catch (JsonException ex)
            {
                throw new YouTubeSyncException("Failed to deserialize YouTube API response", ex);
            }

            var videoRepo = _dataStore.GetRepository<Video>();

            foreach (var item in deserializedResponse.Items.Where(w => w.Snippet.ChannelId == channelId && w.Snippet.Title != "Private video"))
            {
                string videoUri = $"https://youtu.be/{item.Snippet.ResourceId.VideoId}";

                bool alreadyExists = videoRepo.AnyWithFiltersDisabled(w => w.VideoUri == videoUri && w.ApplicationTenantId == applicationTenantId);

                if (!alreadyExists)
                {
                    await AddNewVideo(applicationTenantId, videosPath, item, playlistId, cancellationToken);
                }

                await _dataStore.SaveChangesAsync(cancellationToken);

            }

            return httpClient;
        }

        private async Task AddNewVideo(Guid applicationTenantId, string videosPath, YouTubeVideo item, string sourceGroup, CancellationToken cancellationToken)
        {
            var videoDetailPageTypeId = await _dataStore.GetRepository<PageType>().FirstOrDefaultAsync(new PageTypeFromSystemKeySpecification(PageTypes.VideoDetailPageTypeId, applicationTenantId), s => s.Id, cancellationToken);

            if (videoDetailPageTypeId == Guid.Empty)
            {
                throw new YouTubeSyncException("videoDetailPageTypeId is Empty");
            }

            var entityToAdd = new Video(applicationTenantId: applicationTenantId,
                videoUri: $"https://youtu.be/{item.Snippet.ResourceId.VideoId}",
                publishedDate: item.Snippet.PublishedAt,
                sourceName: "YouTube",
                sourceId: item.Snippet.ResourceId.VideoId,
                sourceGroup: sourceGroup,
                title: WebUtility.HtmlDecode(item.Snippet.Title),
                description: WebUtility.HtmlDecode(item.Snippet.Description),
                thumbnailUrl: item.Snippet.Thumbnails.High.Url,
                videosPath: videosPath,
                pageTypeId: videoDetailPageTypeId);

            var videoRepo = _dataStore.GetRepository<Video>();

            videoRepo.Create(entityToAdd);
        }




    }
}
