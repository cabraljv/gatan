using NUnit.Framework;
using Camitan.Foundation.Geometry;

namespace Camitan.Foundation.Tests
{
    public sealed class AxialCoordTests
    {
        [Test]
        public void NeighborIsExactlyOneStepAway()
        {
            var origin = new AxialCoord(0, 0);
            for (var direction = 0; direction < 6; direction++)
                Assert.That(origin.DistanceTo(origin.Neighbor(direction)), Is.EqualTo(1));
        }

        [Test]
        public void DistanceUsesAxialCubeMetric()
        {
            Assert.That(new AxialCoord(2, -1).DistanceTo(new AxialCoord(-1, 3)), Is.EqualTo(4));
        }

        [Test]
        public void NeighborDirectionIsValidated()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new AxialCoord(0, 0).Neighbor(6));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new AxialCoord(0, 0).Neighbor(-1));
        }

        [Test]
        public void CoordinatesHaveValueEqualityAndStableOrdering()
        {
            Assert.That(new AxialCoord(1, 2), Is.EqualTo(new AxialCoord(1, 2)));
            Assert.That(new AxialCoord(1, 2).CompareTo(new AxialCoord(2, 0)), Is.LessThan(0));
            Assert.That(new AxialCoord(1, 2).CompareTo(new AxialCoord(1, 3)), Is.LessThan(0));
            Assert.That(new AxialCoord(2, 0).CompareTo(new AxialCoord(1, 3)), Is.GreaterThan(0));
            Assert.That(new AxialCoord(1, 2).GetHashCode(), Is.EqualTo(new AxialCoord(1, 2).GetHashCode()));
            Assert.That(new AxialCoord(1, 2).ToString(), Is.EqualTo("(1,2)"));
            Assert.That(new AxialCoord(1, 2) == new AxialCoord(1, 2), Is.True);
            Assert.That(new AxialCoord(1, 2) != new AxialCoord(1, 3), Is.True);
        }
    }
}
