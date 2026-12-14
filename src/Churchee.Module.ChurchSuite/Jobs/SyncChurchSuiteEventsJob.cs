using Churchee.Common.Abstractions.Queue;
using Churchee.Common.Abstractions.Utilities;
using Churchee.Common.Converters;
using Churchee.Common.Helpers;
using Churchee.Common.Storage;
using Churchee.ImageProcessing.Jobs;
using Churchee.Module.ChurchSuite.API;
using Churchee.Module.ChurchSuite.Events.Helpers;
using Churchee.Module.ChurchSuite.Events.Specifications;
using Churchee.Module.ChurchSuite.Helpers;
using Churchee.Module.Events.Entities;
using Churchee.Module.Events.Specifications;
using Churchee.Module.Site.Entities;
using Churchee.Module.Site.Helpers;
using Churchee.Module.Site.Specifications;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text.Json;

namespace Churchee.Module.ChurchSuite.Jobs
{
    public class SyncChurchSuiteEventsJob : IJob
    {
        private readonly IHttpClientFactory _clientFactory;
        private readonly ISettingStore _settingStore;
        private readonly IDataStore _dataStore;
        private readonly IBlobStore _blobStore;
        private readonly JsonSerializerOptions _jsonSerializerOptions;
        private readonly IJobService _jobShedularService;
        private readonly IImageProcessor _imageProcessor;
        private readonly ILogger _logger;

        public SyncChurchSuiteEventsJob(IHttpClientFactory clientFactory, ISettingStore settingStore, IDataStore dataStore, IBlobStore blobStore, IJobService jobShedularService, IImageProcessor imageProcessor, ILogger<SyncChurchSuiteEventsJob> logger)
        {
            _clientFactory = clientFactory;
            _settingStore = settingStore;
            _dataStore = dataStore;
            _blobStore = blobStore;
            _jsonSerializerOptions = new JsonSerializerOptions
            {
                Converters = { new DateTimeIso8601JsonConverter() }
            };
            _jobShedularService = jobShedularService;
            _imageProcessor = imageProcessor;
            _logger = logger;
        }

        public async Task ExecuteAsync(Guid applicationTenantId, CancellationToken cancellationToken)
        {
            var grouped = await GetGroupedData(applicationTenantId);

            if (grouped == null || !grouped.Any())
            {
                return;
            }

            string parentSlug = "/events";

            Guid? parentId = null;

            var parentPage = await _dataStore.GetRepository<Page>().FirstOrDefaultAsync(new EventListingPageSpecification(applicationTenantId), cancellationToken);

            if (parentPage != null)
            {
                parentSlug = parentPage.Url;
                parentId = parentPage.Id;
            }

            var pageTypeId = await _dataStore.GetRepository<PageType>().FirstOrDefaultAsync(new PageTypeFromSystemKeySpecification(PageTypes.EventDetailPageTypeId, applicationTenantId), s => s.Id, cancellationToken);

            var repo = _dataStore.GetRepository<Event>();

            await ProcessGrouping(applicationTenantId, grouped, parentSlug, parentId, pageTypeId, repo, cancellationToken);

        }

        private async Task ProcessGrouping(Guid applicationTenantId, IEnumerable<IGrouping<Grouping, ApiResponse>> grouped, string parentSlug, Guid? parentId, Guid pageTypeId, Common.Abstractions.Storage.IRepository<Event> repo, CancellationToken cancellationToken)
        {
            foreach (var item in grouped)
            {
                string sourceId = item.Key.SourceId;

                var dbEvent = await repo.FirstOrDefaultAsync(new GetEventByChurchSuiteSequenceSpecification(sourceId, applicationTenantId), cancellationToken);

                if (dbEvent == null)
                {
                    await CreateNewEvent(applicationTenantId, parentSlug, parentId, pageTypeId, item, sourceId, cancellationToken);
                }
                else
                {
                    await UpdateEvent(item, dbEvent, applicationTenantId, cancellationToken);
                }

            }
        }

        private async Task UpdateEvent(IGrouping<Grouping, ApiResponse> item, Event dbEvent, Guid applicationTenantId, CancellationToken cancellationToken)
        {

            if (dbEvent.ApplicationTenantId != applicationTenantId)
            {
                return;
            }

            dbEvent.UpdateInformation(item.Key.Name ?? dbEvent.Title, item.Key.Description ?? dbEvent.Description, item.Key.Description ?? dbEvent.Content, item.Key.Featured);

            dbEvent.UpdateLocation(item.Key.LocationName ?? dbEvent.LocationName, null, item.Key.LocationAddress ?? dbEvent.Street, string.Empty, string.Empty, item.Key.LocationLatitude, item.Key.LocationLongitude);

            string imageUrl = item.Key.ImageLargeUrl;

            if (!string.IsNullOrEmpty(imageUrl))
            {
                await ConvertImageToLocalImage(dbEvent, imageUrl, applicationTenantId, cancellationToken);
            }

            var churchSuiteDates = item.Select(s => new { Start = s.DatetimeStart, End = s.DatetimeEnd, BookingUrl = string.Equals(s.SignupOptions?.SignupEnabled, "1", StringComparison.Ordinal) ? s.SignupOptions?.Tickets?.Url : null }).ToList();

            var datesToAdd = churchSuiteDates.Where(ed => !dbEvent.EventDates.Any(a => a.Start.Value.Date == ed.Start.Date)).ToList();

            var datesToRemove = dbEvent.EventDates.Where(ed => !churchSuiteDates.Any(a => a.Start.Date == ed.Start.Value.Date)).ToList();

            if (datesToAdd.Count == 0 && datesToRemove.Count == 0)
            {
                await _dataStore.SaveChangesAsync(cancellationToken);

                return;
            }

            foreach (var date in datesToRemove)
            {
                dbEvent.EventDates.Remove(date);
            }

            foreach (var date in datesToAdd)
            {
                dbEvent.AddDate(Guid.NewGuid(), date.Start, date.End, date.BookingUrl);
            }

            try
            {
                await _dataStore.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to update event {item.Key.Sequence}.", ex);
            }

        }

        private async Task CreateNewEvent(Guid applicationTenantId, string parentSlug, Guid? parentId, Guid pageTypeId, IGrouping<Grouping, ApiResponse> item, string sourceId, CancellationToken cancellationToken)
        {
            var repo = _dataStore.GetRepository<Event>();

            var newEvent = new Event.Builder()
                 .SetApplicationTenantId(applicationTenantId)
                 .SetParentId(parentId)
                 .SetParentSlug(parentSlug)
                 .SetPageTypeId(pageTypeId)
                 .SetSourceName("ChurchSuite")
                 .SetSourceId(sourceId)
                 .SetTitle(item.Key.Name)
                 .SetDescription(item.Key.Name + " at " + item.Key.LocationAddress)
                 .SetContent(item.Key.Description)
                 .SetLocationName(item.Key.LocationName)
                 .SetLatitude(item.Key.LocationLatitude == null ? null : Convert.ToDecimal(item.Key.LocationLatitude.Value))
                 .SetLongitude(item.Key.LocationLongitude == null ? null : Convert.ToDecimal(item.Key.LocationLongitude.Value))
                 .SetImageUrl(item.Key.ImageLargeUrl)
                 .SetFeatured(item.Key.Featured)
                 .SetPublished(true)
                 .Build();

            foreach (var date in item)
            {
                newEvent.AddDate(Guid.NewGuid(), date.DatetimeStart, date.DatetimeEnd, string.Equals(date.SignupOptions?.SignupEnabled, "1", StringComparison.Ordinal) ? date.SignupOptions?.Tickets?.Url : null);
            }

            await ConvertImageToLocalImage(newEvent, newEvent.ImageUrl, applicationTenantId, cancellationToken);

            SuffixGeneration.AddUniqueSuffixIfNeeded(newEvent, _dataStore.GetRepository<Event>());

            repo.Create(newEvent);

            try
            {
                await _dataStore.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to create event {item.Key.SourceId}.", ex);
            }

        }

        internal async Task<IEnumerable<IGrouping<Grouping, ApiResponse>>> GetGroupedData(Guid applicationTenantId)
        {
            var result = await GetFeedResult(applicationTenantId);

            if (result == null || !result.Any())
            {
                return [];
            }

            var activeEvents = result.Where(x => string.Equals(x.Status, "confirmed", StringComparison.OrdinalIgnoreCase));

            var grouped = activeEvents.GroupBy(x => new Grouping
            {
                SourceId = x.Sequence?.ToString(CultureInfo.InvariantCulture)
                    ?? x.Identifier
                    ?? x.Id.ToString(CultureInfo.InvariantCulture),
                Sequence = x.Sequence,
                Name = x.Name,
                Description = x.Description,
                LocationName = x.Location?.Name,
                LocationAddress = x.Location?.Address,
                LocationLatitude = x.Location?.Latitude == null ? null : Convert.ToDecimal(x.Location.Latitude.Value),
                LocationLongitude = x.Location?.Longitude == null ? null : Convert.ToDecimal(x.Location.Longitude.Value),
                ImageSmallUrl = x.Images?.Small?.Url,
                ImageMediumUrl = x.Images?.Medium?.Url,
                ImageLargeUrl = x.Images?.Large?.Url,
                Featured = x.SignupOptions?.Public?.Featured ?? false
            });

            return grouped;
        }

        internal async Task<IEnumerable<ApiResponse>> GetFeedResult(Guid tenantId)
        {
            var client = _clientFactory.CreateClient();

            string churchSuiteUri = await _settingStore.GetSettingValue(Guid.Parse(SettingKeys.ChurchSuiteEventsUrl), tenantId);

            HttpResponseMessage responseMessage;

            try
            {
                responseMessage = await client.GetAsync(new Uri(churchSuiteUri), CancellationToken.None);

                responseMessage.EnsureSuccessStatusCode();
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Failed to get feed {ChurchSuiteUri}, response code {StatusCode}", churchSuiteUri, ex.StatusCode);

                return [];
            }

            string content = await responseMessage.Content.ReadAsStringAsync();

            return string.IsNullOrEmpty(content) ? [] : JsonSerializer.Deserialize<List<ApiResponse>>(content, _jsonSerializerOptions);
        }

        private async Task ConvertImageToLocalImage(Event churchSuiteEvent, string churchSuiteImageUrl, Guid applicationTenantId, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(churchSuiteImageUrl))
            {
                return;
            }

            HttpResponseMessage responseMessage;

            try
            {
                using var client = _clientFactory.CreateClient();

                responseMessage = await client.GetAsync(new Uri(churchSuiteImageUrl), cancellationToken);

                responseMessage.EnsureSuccessStatusCode();
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Error downloading churchSuite Event image for event {EventId}, status code: {StatusCode}", churchSuiteEvent.Id, ex.StatusCode);

                return;
            }

            await using var tempFileStream = await responseMessage.Content.ReadAsStreamAsync(cancellationToken);

            string hash = await Hasher.HashFirst64KbAsync(tempFileStream, cancellationToken);

            if (string.Equals(churchSuiteEvent.ImageCheckHash, hash, StringComparison.Ordinal))
            {
                return;
            }

            try
            {
                using var webPStream = await _imageProcessor.ConvertToWebP(tempFileStream, cancellationToken);

                string friendlyFileName = $"{churchSuiteEvent.Title.ToURL()}.webp";

                string finalImagePath = await _blobStore.SaveAsync(applicationTenantId, $"/img/events/{friendlyFileName}", webPStream, true, cancellationToken);

                churchSuiteEvent.SetImageUrl($"/img/events/{friendlyFileName}");

                churchSuiteEvent.SetImageCheckHash(hash);

                _jobShedularService.QueueJob<ImageCropsGenerator>(x => x.CreateCropsAsync(applicationTenantId, finalImagePath, true, CancellationToken.None));
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Error processing churchSuite Event image for event {churchSuiteEvent.Id}", ex);
            }
        }
    }
}
