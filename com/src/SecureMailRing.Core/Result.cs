using System;

namespace SecureMailRing.Core
{
    /// <summary>Errors are values, never thrown across the core boundary.</summary>
    public readonly struct Result<T, TError>
    {
        private readonly T _value;
        private readonly TError _error;

        private Result(bool ok, T value, TError error)
        {
            IsOk = ok;
            _value = value;
            _error = error;
        }

        public bool IsOk { get; }

        public T Value => IsOk ? _value : throw new InvalidOperationException("Result holds an error.");

        public TError Error => !IsOk ? _error : throw new InvalidOperationException("Result holds a value.");

        public static Result<T, TError> Ok(T value) => new Result<T, TError>(true, value, default!);

        public static Result<T, TError> Fail(TError error) => new Result<T, TError>(false, default!, error);
    }
}
