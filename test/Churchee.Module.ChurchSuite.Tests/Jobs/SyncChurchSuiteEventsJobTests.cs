using Churchee.Common.Abstractions.Queue;
using Churchee.Common.Abstractions.Storage;
using Churchee.Common.Abstractions.Utilities;
using Churchee.Common.Storage;
using Churchee.Module.ChurchSuite.API;
using Churchee.Module.ChurchSuite.Events.Helpers;
using Churchee.Module.ChurchSuite.Events.Specifications;
using Churchee.Module.ChurchSuite.Jobs;
using Churchee.Module.Events.Entities;
using Churchee.Module.Events.Specifications;
using Churchee.Module.Site.Entities;
using Churchee.Test.Helpers;
using Churchee.Test.Helpers.Validation;
using Microsoft.Extensions.Logging;
using Moq;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Churchee.Module.ChurchSuite.Tests.Jobs
{
    public class SyncChurchSuiteEventsJobTests
    {

        private readonly Mock<IHttpClientFactory> _httpClientFactory = new();
        private readonly Mock<ISettingStore> _settingStore = new();
        private readonly Mock<IDataStore> _dataStore = new();
        private readonly Mock<IBlobStore> _blobStore = new();
        private readonly Mock<ILogger<SyncChurchSuiteEventsJob>> _logger = new();
        private readonly Mock<IJobService> _jobService = new();
        private readonly Mock<IImageProcessor> _imageProcessor = new();
        private readonly Mock<IRepository<Event>> eventRepoMock = new();
        private readonly Mock<IRepository<EventDate>> eventDateRepoMock = new();
        private readonly Mock<IRepository<PageType>> pageTypeRepoMock = new();
        private readonly Mock<IRepository<Page>> pageRepoMock = new();

        private readonly Guid tenantId;

        public SyncChurchSuiteEventsJobTests()
        {

            tenantId = Guid.NewGuid();

            _dataStore.Setup(x => x.GetRepository<Event>()).Returns(eventRepoMock.Object);
            _dataStore.Setup(x => x.GetRepository<PageType>()).Returns(pageTypeRepoMock.Object);
            _dataStore.Setup(x => x.GetRepository<Page>()).Returns(pageRepoMock.Object);
            _dataStore.Setup(x => x.GetRepository<EventDate>()).Returns(eventDateRepoMock.Object);
            _settingStore.Setup(x => x.GetSettingValue(It.IsAny<Guid>(), tenantId)).ReturnsAsync("page-id");
            _settingStore.Setup(x => x.GetSettingValue(Guid.Parse(SettingKeys.ChurchSuiteEventsUrl), tenantId)).ReturnsAsync("https://localhost");
            _logger.Setup(s => s.IsEnabled(LogLevel.Error)).Returns(true);

        }

        [Fact]
        public async Task GetGroupedData_With_Test_Api_Returns_Data()
        {
            // Arrange
            _settingStore.Setup(x => x.GetSettingValue(It.IsAny<Guid>(), tenantId)).ReturnsAsync("https://demo.churchsuite.com/embed/calendar/json");

            string json = JsonSerializer.Serialize(new List<ApiResponse>() {

                new() {
                    Id = 1,
                    Name = "Test Event",
                    Sequence = 1234,
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true,
                },
                new() {
                    Id = 2,
                    Name = "Test Event",
                    Sequence = 1234,
                    DatetimeStart = DateTime.UtcNow.AddDays(1),
                    DatetimeEnd = DateTime.UtcNow.AddDays(1).AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true
                }
            });

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);

            var result = await cut.GetGroupedData(tenantId);

            result.Count().Should().BeGreaterThan(0);
        }

        [Fact]
        public async Task ExecuteAsync_Does_Nothing_When_Nothing_Returned()
        {
            // Arrange
            string json = JsonSerializer.Serialize(new List<ApiResponse>());

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            _dataStore.Verify(v => v.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ExecuteAsync_Creates_SingleEvent_When_Two_Events_With_Same_Sequence()
        {
            // Arrange
            string json = JsonSerializer.Serialize(new List<ApiResponse>() {
                new() {
                    Id = 1,
                    Name = "Test Event",
                    Sequence = 1234,
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true,
                },
                new() {
                    Id = 2,
                    Name = "Test Event",
                    Sequence = 1234,
                    DatetimeStart = DateTime.UtcNow.AddDays(1),
                    DatetimeEnd = DateTime.UtcNow.AddDays(1).AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true
                }

            });

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            eventRepoMock.Verify(r => r.Create(It.IsAny<Event>()), Times.Once);
            _dataStore.Verify(v => v.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task ExecuteAsync_Creates_Two_Events_When_Not_Same_Sequence()
        {
            // Arrange
            string json = JsonSerializer.Serialize(new List<ApiResponse>() {
                new() {
                    Id = 1,
                    Name = "Test Event",
                    Sequence = 9876,
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true,
                },
                new() {
                    Id = 2,
                    Name = "Test Event",
                    Sequence = 1234,
                    DatetimeStart = DateTime.UtcNow.AddDays(1),
                    DatetimeEnd = DateTime.UtcNow.AddDays(1).AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true
                }

            });

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            eventRepoMock.Verify(r => r.Create(It.IsAny<Event>()), Times.Exactly(2));
            _dataStore.Verify(v => v.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Exactly(2));
        }


        [Fact]
        public async Task ExecuteAsync_Adds_Event_Date_When_Already_Exists()
        {
            // Arrange
            string json = JsonSerializer.Serialize(new List<ApiResponse>() {
                new() {
                    Id = 1,
                    Name = "Test Event",
                    Sequence = 9876,
                    DatetimeStart = DateTime.UtcNow.AddDays(1),
                    DatetimeEnd = DateTime.UtcNow.AddDays(1).AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true,
                }
            });

            var existingEvent = new Event.Builder()
                .SetSourceId("9876")
                .SetApplicationTenantId(tenantId)
                .SetTitle("Existing Event")
                .SetDescription("This is an existing event")
                .SetDates(DateTime.UtcNow, DateTime.UtcNow.AddHours(1))
                .Build();

            eventRepoMock.Setup(s => s.FirstOrDefaultAsync(It.IsAny<GetEventByChurchSuiteSequenceSpecification>(), It.IsAny<CancellationToken>())).ReturnsAsync(existingEvent);

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            eventRepoMock.Verify(r => r.Create(It.IsAny<Event>()), Times.Never);
            _dataStore.Verify(v => v.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        }


        [Fact]
        public async Task Http_Response_Error_Gets_Logged()
        {
            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.Forbidden, "Epic fail");

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            _logger.Verify(l => l.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((o, _) => o!.ToString()!.Contains("Failed to get feed")),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }

        [Fact]
        public async Task Image_Download_Error_Gets_Logged()
        {

            // Arrange
            string json = JsonSerializer.Serialize(new List<ApiResponse>() {
                new() {
                    Id = 1,
                    Name = "Test Event",
                    Sequence = 9876,
                    DatetimeStart = DateTime.UtcNow.AddDays(1),
                    DatetimeEnd = DateTime.UtcNow.AddDays(1).AddHours(1),
                    Description = "This is a test event",
                    Status = "confirmed",
                    PublicVisible = true,
                    Images = new Images
                    {
                       Large = new Image { Url = "http://localhost/images/large.jpg" }
                    }
                }
            });


            var jsonResponse = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };

            var imageResponse = new HttpResponseMessage(HttpStatusCode.Forbidden);

            using var fakeHandler = new FakeHttpMessageHandler(jsonResponse, imageResponse);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            _logger.Verify(l => l.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((o, _) => o!.ToString()!.Contains("Error downloading churchSuite Event image")),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
                Times.Once);
        }

        [Fact]
        public async Task ExecuteAsync_Groups_All_Occurrences_With_The_Same_Sequence()
        {
            // Arrange
            var createdEvents = new List<Event>();

            eventRepoMock
                .Setup(r => r.Create(It.IsAny<Event>()))
                .Callback<Event>(createdEvents.Add);

            string json = TwoJsonEntriesWithSameSequenceId();

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory
                .Setup(f => f.CreateClient(string.Empty))
                .Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(
                _httpClientFactory.Object,
                _settingStore.Object,
                _dataStore.Object,
                _blobStore.Object,
                _jobService.Object,
                _imageProcessor.Object,
                _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            createdEvents.Count.Should().Be(1);

            var createdEvent = createdEvents.Single();

            createdEvent.SourceId.Should().Be("982");
            createdEvent.Title.Should().Be("Stay and Play");
            createdEvent.Content.Should().Be("First occurrence description.");
            createdEvent.EventDates.Should().HaveCount(2);
        }

        [Fact]
        public async Task GetFeedResult_ReturnsEmpty_WhenResponseContentIsEmpty()
        {
            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, string.Empty);
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var cut = CreateJob();

            var result = await cut.GetFeedResult(tenantId);

            result.Should().BeEmpty();
        }

        [Fact]
        public async Task GetGroupedData_IgnoresUnconfirmedEvents()
        {
            string json = JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 1,
                    Name = "Draft event",
                    Status = "draft",
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1)
                }
            });

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var result = await CreateJob().GetGroupedData(tenantId);

            result.Should().BeEmpty();
        }

        [Fact]
        public async Task ExecuteAsync_UsesExistingEventListingPageAsParent()
        {
            var parentPage = new Page(
                tenantId,
                "Events",
                "/calendar",
                "Events listing",
                Guid.NewGuid(),
                null,
                false);
            var createdEvents = new List<Event>();

            pageRepoMock
                .Setup(r => r.FirstOrDefaultAsync(It.IsAny<EventListingPageSpecification>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(parentPage);
            eventRepoMock
                .Setup(r => r.Create(It.IsAny<Event>()))
                .Callback<Event>(createdEvents.Add);

            string json = JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 123,
                    Name = "Event",
                    Status = "confirmed",
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1)
                }
            });
            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            await CreateJob().ExecuteAsync(tenantId, CancellationToken.None);

            var createdEvent = createdEvents.Single();
            createdEvent.ParentId.Should().Be(parentPage.Id);
            createdEvent.Url.Should().Be("/calendar/event");
        }

        [Fact]
        public async Task ExecuteAsync_DoesNotUpdateEventForAnotherTenant()
        {
            var existingEvent = new Event.Builder()
                .SetApplicationTenantId(Guid.NewGuid())
                .SetSourceId("123")
                .SetTitle("Existing")
                .Build();
            eventRepoMock.Setup(r => r.FirstOrDefaultAsync(It.IsAny<GetEventByChurchSuiteSequenceSpecification>(), It.IsAny<CancellationToken>())).ReturnsAsync(existingEvent);

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 123,
                    Name = "Updated",
                    Status = "confirmed",
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1)
                }
            }));
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            await CreateJob().ExecuteAsync(tenantId, CancellationToken.None);

            existingEvent.Title.Should().Be("Existing");
            _dataStore.Verify(s => s.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task ExecuteAsync_UpdatesDates_WhenOccurrenceChanges()
        {
            var oldStart = new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
            var newStart = new DateTime(2026, 1, 2, 10, 0, 0, DateTimeKind.Utc);
            var existingEvent = new Event.Builder()
                .SetApplicationTenantId(tenantId)
                .SetSourceId("123")
                .SetTitle("Existing")
                .SetDates(oldStart, oldStart.AddHours(1))
                .Build();
            eventRepoMock.Setup(r => r.FirstOrDefaultAsync(It.IsAny<GetEventByChurchSuiteSequenceSpecification>(), It.IsAny<CancellationToken>())).ReturnsAsync(existingEvent);

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 123,
                    Name = "Updated",
                    Status = "confirmed",
                    DatetimeStart = newStart,
                    DatetimeEnd = newStart.AddHours(1)
                }
            }));
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            await CreateJob().ExecuteAsync(tenantId, CancellationToken.None);

            existingEvent.EventDates.Should().ContainSingle(d => d.Start == newStart);
            existingEvent.EventDates.Should().NotContain(d => d.Start == oldStart);
        }

        [Fact]
        public async Task ExecuteAsync_WrapsUpdateSaveFailure()
        {
            var existingEvent = new Event.Builder()
                .SetApplicationTenantId(tenantId)
                .SetSourceId("123")
                .SetTitle("Existing")
                .SetDates(DateTime.UtcNow, DateTime.UtcNow.AddHours(1))
                .Build();
            eventRepoMock.Setup(r => r.FirstOrDefaultAsync(It.IsAny<GetEventByChurchSuiteSequenceSpecification>(), It.IsAny<CancellationToken>())).ReturnsAsync(existingEvent);
            _dataStore.Setup(s => s.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("save failed"));

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 123,
                    Name = "Updated",
                    Status = "confirmed",
                    DatetimeStart = DateTime.UtcNow.AddDays(1),
                    DatetimeEnd = DateTime.UtcNow.AddDays(1).AddHours(1)
                }
            }));
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateJob().ExecuteAsync(tenantId, CancellationToken.None));

            exception.Message.Should().Contain("Failed to update event 123");
            exception.InnerException.Should().NotBeNull();
        }

        [Fact]
        public async Task ExecuteAsync_WrapsCreateSaveFailure()
        {
            _dataStore.Setup(s => s.SaveChangesAsync(It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("save failed"));
            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 123,
                    Name = "Event",
                    Status = "confirmed",
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1)
                }
            }));
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateJob().ExecuteAsync(tenantId, CancellationToken.None));

            exception.Message.Should().Contain("Failed to create event 123");
            exception.InnerException.Should().NotBeNull();
        }

        [Fact]
        public async Task ExecuteAsync_ProcessesAndStoresSuccessfulImage()
        {
            var createdEvents = new List<Event>();
            eventRepoMock.Setup(r => r.Create(It.IsAny<Event>())).Callback<Event>(createdEvents.Add);
            _imageProcessor.Setup(p => p.ConvertToWebP(It.IsAny<Stream>(), It.IsAny<CancellationToken>())).ReturnsAsync(new MemoryStream([1, 2, 3]));
            _blobStore.Setup(b => b.SaveAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Stream>(), true, It.IsAny<CancellationToken>())).ReturnsAsync("/img/events/event.webp");

            string json = JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 123,
                    Name = "Event",
                    Status = "confirmed",
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1),
                    Images = new Images { Large = new Image { Url = "http://localhost/image.jpg" } }
                }
            });
            using var fakeHandler = new FakeHttpMessageHandler(
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) },
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([4, 5, 6]) });
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            await CreateJob().ExecuteAsync(tenantId, CancellationToken.None);

            _blobStore.Verify(b => b.SaveAsync(tenantId, "/img/events/event.webp", It.IsAny<Stream>(), true, It.IsAny<CancellationToken>()), Times.Once);
            createdEvents.Single().ImageUrl.Should().Be("/img/events/event.webp");
            string.IsNullOrEmpty(createdEvents.Single().ImageCheckHash).Should().BeFalse();
        }

        [Fact]
        public async Task ExecuteAsync_WrapsImageProcessingFailure()
        {
            _imageProcessor
                .Setup(p => p.ConvertToWebP(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new Exception("conversion failed"));

            string json = JsonSerializer.Serialize(new List<ApiResponse>
            {
                new()
                {
                    Id = 1,
                    Sequence = 123,
                    Name = "Event",
                    Status = "confirmed",
                    DatetimeStart = DateTime.UtcNow,
                    DatetimeEnd = DateTime.UtcNow.AddHours(1),
                    Images = new Images { Large = new Image { Url = "http://localhost/image.jpg" } }
                }
            });
            using var fakeHandler = new FakeHttpMessageHandler(
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) },
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([4, 5, 6]) });
            using var httpClient = new HttpClient(fakeHandler);
            _httpClientFactory.Setup(f => f.CreateClient(string.Empty)).Returns(httpClient);

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateJob().ExecuteAsync(tenantId, CancellationToken.None));

            exception.Message.Should().Contain("Error processing churchSuite Event image");
            exception.InnerException.Should().NotBeNull();
        }

        private SyncChurchSuiteEventsJob CreateJob()
        {
            return new SyncChurchSuiteEventsJob(_httpClientFactory.Object, _settingStore.Object, _dataStore.Object, _blobStore.Object, _jobService.Object, _imageProcessor.Object, _logger.Object);
        }



        [Fact]
        public async Task ExecuteAsync_Creates_SeparateEvents_When_Sequence_Is_Null()
        {
            // Arrange
            var createdEvents = new List<Event>();

            eventRepoMock
                .Setup(r => r.Create(It.IsAny<Event>()))
                .Callback<Event>(createdEvents.Add);

            string json = TwoUniqueJsonEntriesWithNoSequenceSet();

            using var fakeHandler = new FakeHttpMessageHandler(HttpStatusCode.OK, json);

            using var httpClient = new HttpClient(fakeHandler)
            {
                BaseAddress = new Uri("http://localhost/")
            };

            _httpClientFactory
                .Setup(f => f.CreateClient(string.Empty))
                .Returns(httpClient);

            var cut = new SyncChurchSuiteEventsJob(
                _httpClientFactory.Object,
                _settingStore.Object,
                _dataStore.Object,
                _blobStore.Object,
                _jobService.Object,
                _imageProcessor.Object,
                _logger.Object);

            // Act
            await cut.ExecuteAsync(tenantId, CancellationToken.None);

            // Assert
            createdEvents.Should().HaveCount(2);

            createdEvents.Should().ContainSingle(e =>
                e.SourceId == "xjiggo3l" &&
                e.Title == "Carols in the Car Park" &&
                e.Content == "Join us for carols outside.");

            createdEvents.Should().ContainSingle(e =>
                e.SourceId == "jpbuldgq" &&
                e.Title == "Christmas Eve Service" &&
                e.Content == "Our Christmas Eve service.");
        }

        private static string TwoUniqueJsonEntriesWithNoSequenceSet()
        {
            return JsonSerializer.Serialize(new List<ApiResponse>
            {
                new() {
                    Id = 1034,
                    Identifier = "xjiggo3l",
                    Sequence = null,
                    Name = "Carols in the Car Park",
                    DatetimeStart = new DateTime(2026, 12, 20, 16, 0, 0, DateTimeKind.Unspecified),
                    DatetimeEnd = new DateTime(2026, 12, 20, 17, 0, 0, DateTimeKind.Unspecified),
                    Description = "Join us for carols outside.",
                    Status = "confirmed",
                    PublicVisible = true
                },
                new() {
                    Id = 1032,
                    Identifier = "jpbuldgq",
                    Sequence = null,
                    Name = "Christmas Eve Service",
                    DatetimeStart = new DateTime(2026, 12, 24, 20, 0, 0, DateTimeKind.Unspecified),
                    DatetimeEnd = new DateTime(2026, 12, 24, 21, 0, 0, DateTimeKind.Unspecified),
                    Description = "Our Christmas Eve service.",
                    Status = "confirmed",
                    PublicVisible = true
                }
            });
        }

        private static string TwoJsonEntriesWithSameSequenceId()
        {
            return JsonSerializer.Serialize(new List<ApiResponse>
            {
                new() {
                    Id = 1,
                    Identifier = "occurrence-one",
                    Sequence = 982,
                    Name = "Stay and Play",
                    DatetimeStart = new DateTime(2026, 12, 14, 15, 30, 0, DateTimeKind.Unspecified),
                    DatetimeEnd = new DateTime(2026, 12, 14, 16, 30, 0, DateTimeKind.Unspecified),
                    Description = "First occurrence description.",
                    Status = "confirmed",
                    PublicVisible = true
                },
                new() {
                    Id = 2,
                    Identifier = "occurrence-two",
                    Sequence = 982,
                    Name = "Stay and Play",
                    DatetimeStart = new DateTime(2026, 12, 21, 15, 30, 0, DateTimeKind.Unspecified),
                    DatetimeEnd = new DateTime(2026, 12, 21, 16, 30, 0, DateTimeKind.Unspecified),
                    Description = "Second occurrence description.",
                    Status = "confirmed",
                    PublicVisible = true
                }
            });
        }
    }
}

