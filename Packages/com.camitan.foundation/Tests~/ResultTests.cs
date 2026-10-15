using System;
using NUnit.Framework;
using Camitan.Foundation;

namespace Camitan.Foundation.Tests
{
    public sealed class ResultTests
    {
        [Test]
        public void SuccessExposesValue()
        {
            var result = Result<int>.Success(9);
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.EqualTo(9));
        }

        [Test]
        public void FailureExposesReasonAndRejectsValueAccess()
        {
            var result = Result<int>.Failure("invalid");
            Assert.That(result.IsFailure, Is.True);
            Assert.That(result.Error, Is.EqualTo("invalid"));
            Assert.Throws<InvalidOperationException>(() => _ = result.Value);
        }

        [Test]
        public void FailureRequiresReason()
        {
            Assert.Throws<ArgumentException>(() => Result<int>.Failure(" "));
        }
    }
}
