using System;

namespace Camitan.Foundation
{
    /// <summary>Represents either a successful value or a validation failure.</summary>
    public readonly struct Result<T>
    {
        private readonly T _value;
        private Result(bool isSuccess, T value, string error)
        {
            IsSuccess = isSuccess;
            _value = value;
            Error = error;
        }

        public bool IsSuccess { get; }
        public bool IsFailure => !IsSuccess;
        public string Error { get; }
        public T Value => IsSuccess ? _value : throw new InvalidOperationException("A failed result has no value.");
        public static Result<T> Success(T value) => new Result<T>(true, value, string.Empty);
        public static Result<T> Failure(string error)
        {
            if (string.IsNullOrWhiteSpace(error)) throw new ArgumentException("An error message is required.", nameof(error));
            return new Result<T>(false, default!, error);
        }
    }
}
