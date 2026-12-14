using Xunit;

namespace Churchee.Test.Helpers.Validation
{
    public class CollectionValidationTester<T>
    {
        private readonly ICollection<T> _instance;

        public CollectionValidationTester(ICollection<T> instance)
        {
            _instance = instance;
        }

        public void BeEmpty()
        {
            Assert.Empty(_instance);
        }

        public void ContainSingle(Predicate<T> predicate)
        {
            Assert.Single(_instance, predicate);
        }

        public void NotContain(Predicate<T> predicate)
        {
            Assert.DoesNotContain(_instance, predicate);
        }

        public void NotBeNull()
        {
            Assert.NotNull(_instance);
        }

        public void BeNull()
        {
            Assert.Null(_instance);
        }

        public void HaveCount(int count)
        {
            Assert.Equal(_instance.Count, count);
        }

        public void Contain(T v)
        {
            Assert.NotNull(_instance);
            Assert.Contains(_instance, x => !object.Equals(x, default(T)) && x!.Equals(v));
        }
    }
}
