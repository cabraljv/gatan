using NUnit.Framework;
using Camitan.Foundation.Randomness;

namespace Camitan.Foundation.Tests
{
    public sealed class DeterministicRandomTests
    {
        [Test]
        public void SameSeedProducesSameSequence()
        {
            var first = new DeterministicRandom(42);
            var second = new DeterministicRandom(42);
            for (var i = 0; i < 32; i++) Assert.That(first.NextUInt32(), Is.EqualTo(second.NextUInt32()));
        }

        [Test]
        public void ZeroSeedIsSupportedAndProducesNonzeroValues()
        {
            var random = new DeterministicRandom(0);
            Assert.That(random.NextUInt32(), Is.Not.EqualTo(0));
        }

        [Test]
        public void NextIntStaysInRequestedRange()
        {
            var random = new DeterministicRandom(7);
            for (var i = 0; i < 100; i++) Assert.That(random.NextInt(3, 8), Is.InRange(3, 7));
        }

        [Test]
        public void NextIntRejectsEmptyRange()
        {
            var random = new DeterministicRandom(1);
            Assert.Throws<System.ArgumentOutOfRangeException>(() => random.NextInt(0));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => random.NextInt(4, 4));
        }
    }
}
