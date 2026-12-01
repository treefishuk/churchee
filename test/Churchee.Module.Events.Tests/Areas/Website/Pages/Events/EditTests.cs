using Bunit;
using Bunit.TestDoubles;
using Churchee.Common.ResponseTypes;
using Churchee.Module.Events.Areas.Website.Pages.Events;
using Churchee.Module.Events.Features.Commands;
using Churchee.Module.Events.Features.Queries;
using Churchee.Module.Events.Models;
using Churchee.Module.UI.Components;
using Churchee.Test.Helpers.Blazor;
using Churchee.Test.Helpers.Validation;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;

namespace Churchee.Module.Events.Tests.Areas.Website.Pages.Events
{
    public class EditTests : BasePageTests
    {
        [Fact]
        public void EditEvent_HasCorrectName()
        {
            //arrange
            SetupGetDetailByIdResponse();

            SetInitialUrl<Edit>();

            //act
            var cut = Render<Edit>();

            //assert
            var pageName = cut.FindComponent<PageName>();

            pageName.Instance.Name.Should().Be("Edit Event");
        }

        [Fact]
        public void EditEvent_ClickCancel_ReturnsToIndex()
        {
            //arrange
            SetupGetDetailByIdResponse();

            var cut = Render<Edit>();

            //act
            cut.Find(".sticky-formButtons .rz-danger").Click();

            //assert
            var navMan = Services.GetRequiredService<BunitNavigationManager>();
            navMan.Uri.Should().Be("http://localhost/management/events");

        }

        [Fact]
        public void EditEvent_FormInvalid_ClickSave_StaysOnPage()
        {
            //arrange
            SetupGetDetailByIdResponse();

            var cut = Render<Edit>();

            //act
            cut.Instance.InputModel.Title = string.Empty;

            cut.Find(".sticky-formButtons .rz-success").Click();

            //assert
            var navMan = Services.GetRequiredService<BunitNavigationManager>();
            navMan.Uri.Should().NotBe("http://localhost/management/events");

        }

        [Fact]
        public void EditEvent_FormValid_ClickSave_ReturnsToIndex()
        {
            //arrange
            SetupGetDetailByIdResponse();
            SetupUpdateEventCommandResponse();

            var cut = Render<Edit>(parameters => parameters.Add(p => p.Id, Guid.NewGuid()));

            //act
            cut.Find(".sticky-formButtons .rz-success").Click();

            //assert
            NotificationService.Notifications.Count.Should().Be(1);
            NotificationService.Notifications[0].Summary.Should().Be("Saved Successfully");
            NotificationService.Notifications[0].Severity.Should().Be(NotificationSeverity.Success);

        }

        private void SetupGetDetailByIdResponse()
        {
            var mediatorResponse = new GetDetailByIdResponse.Builder()
                  .SetTitle("Title")
                  .SetDescription("Description")
                  .SetContent("")
                  .SetImageUrl("/img/test.jpg")
                  .SetLocationName("Somewhere")
                  .SetCity("Emerald")
                  .SetStreet("Yellow Brick Road")
                  .SetPostCode("OZ1 TWW")
                  .SetCountry("Kansas")
                  .SetLatitude(39.105092049099866m)
                  .SetLongitude(-94.62311716634233m)
                  .SetDates([
                    new EventDateModel(DateTime.Now, DateTime.Now.AddMinutes(90))
                  ])
                  .Build();

            MockMediator.Setup(s => s.Send(It.IsAny<GetDetailByIdQuery>(), default)).ReturnsAsync(mediatorResponse);
        }

        private void SetupUpdateEventCommandResponse()
        {
            MockMediator.Setup(s => s.Send(It.IsAny<UpdateEventCommand>(), It.IsAny<CancellationToken>())).ReturnsAsync(new CommandResponse());
        }
    }
}
