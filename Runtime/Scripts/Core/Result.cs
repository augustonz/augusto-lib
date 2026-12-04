using System;

namespace AugustoLib
{
    /// <summary>Outcome of an operation that can fail without throwing.</summary>
    public readonly struct Result
    {
        public bool IsSuccess { get; }
        public string Error { get; }
        public Exception Exception { get; }

        Result(bool success, string error, Exception exception)
        {
            IsSuccess = success;
            Error = error;
            Exception = exception;
        }

        public bool IsFailure => !IsSuccess;

        public static Result Success() => new(true, null, null);
        public static Result Failure(string error) => new(false, error, null);
        public static Result Failure(Exception exception) => new(false, exception?.Message, exception);

        public static Result<T> Success<T>(T value) => Result<T>.Success(value);
        public static Result<T> Failure<T>(string error) => Result<T>.Failure(error);
        public static Result<T> Failure<T>(Exception exception) => Result<T>.Failure(exception);

        public override string ToString() => IsSuccess ? "Success" : $"Failure: {Error}";
    }

    /// <summary>Outcome of an operation that returns a value or fails without throwing.</summary>
    public readonly struct Result<T>
    {
        readonly T _value;

        public bool IsSuccess { get; }
        public string Error { get; }
        public Exception Exception { get; }

        Result(bool success, T value, string error, Exception exception)
        {
            IsSuccess = success;
            _value = value;
            Error = error;
            Exception = exception;
        }

        public bool IsFailure => !IsSuccess;

        public T Value => IsSuccess ? _value : throw new InvalidOperationException($"Result has no value: {Error}");

        public static Result<T> Success(T value) => new(true, value, null, null);
        public static Result<T> Failure(string error) => new(false, default, error, null);
        public static Result<T> Failure(Exception exception) => new(false, default, exception?.Message, exception);

        public T GetValueOrDefault(T fallback = default) => IsSuccess ? _value : fallback;

        public bool TryGetValue(out T value)
        {
            value = _value;
            return IsSuccess;
        }

        public Result<TOut> Map<TOut>(Func<T, TOut> map) =>
            IsSuccess ? Result<TOut>.Success(map(_value)) : new Result<TOut>().WithFailure(Error, Exception);

        public Result<T> OnSuccess(Action<T> action)
        {
            if (IsSuccess) action?.Invoke(_value);
            return this;
        }

        public Result<T> OnFailure(Action<string> action)
        {
            if (!IsSuccess) action?.Invoke(Error);
            return this;
        }

        internal Result<T> WithFailure(string error, Exception exception) => new(false, default, error, exception);

        public static implicit operator Result<T>(T value) => Success(value);

        public override string ToString() => IsSuccess ? $"Success: {_value}" : $"Failure: {Error}";
    }
}
