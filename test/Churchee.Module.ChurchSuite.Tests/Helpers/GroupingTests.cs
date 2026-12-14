using Churchee.Module.ChurchSuite.Helpers;
using Churchee.Test.Helpers.Validation;

namespace Churchee.Module.ChurchSuite.Tests.Helpers
{
    public class GroupingTests
    {
        [Fact]
        public void Equals_ReturnsTrue_WhenSourceIdsMatch()
        {
            // Arrange
            var first = new Grouping
            {
                SourceId = "event-123",
                Name = "First event"
            };
            var second = new Grouping
            {
                SourceId = "event-123",
                Name = "Different event"
            };

            // Act
            var result = first.Equals(second);

            // Assert
            result.Should().BeTrue();
        }

        [Fact]
        public void Equals_ReturnsFalse_WhenSourceIdsDoNotMatch()
        {
            // Arrange
            var first = new Grouping { SourceId = "event-123" };
            var second = new Grouping { SourceId = "event-456" };

            // Act
            var result = first.Equals(second);

            // Assert
            result.Should().BeFalse();
        }

        [Fact]
        public void Equals_ReturnsFalse_WhenComparedWithDifferentType()
        {
            // Arrange
            var grouping = new Grouping { SourceId = "event-123" };

            // Act
            var result = grouping.Equals("event-123");

            // Assert
            result.Should().BeFalse();
        }

        [Fact]
        public void GetHashCode_ReturnsSameValue_WhenSourceIdsMatch()
        {
            // Arrange
            var first = new Grouping { SourceId = "event-123" };
            var second = new Grouping { SourceId = "event-123" };

            // Act
            var firstHashCode = first.GetHashCode();
            var secondHashCode = second.GetHashCode();

            // Assert
            firstHashCode.Should().Be(secondHashCode);
        }

        [Fact]
        public void GetHashCode_ReturnsDifferentValue_WhenSourceIdsDiffer()
        {
            // Arrange
            var first = new Grouping { SourceId = "event-123" };
            var second = new Grouping { SourceId = "event-456" };

            // Act
            var firstHashCode = first.GetHashCode();
            var secondHashCode = second.GetHashCode();

            // Assert
            firstHashCode.Should().NotBe(secondHashCode);
        }
    }
}
