using System.Diagnostics.CodeAnalysis;

namespace PhotoHub.Application.Common.Models;

public class Result
{
    protected Result(bool isSuccess, Error? error)
    {
        if (isSuccess && error is not null)
        {
            throw new InvalidOperationException("A successful result cannot contain an error.");
        }

        if (!isSuccess && error is null)
        {
            throw new InvalidOperationException("A failed result must contain an error.");
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public Error? Error { get; }

    public static Result Success() => new(isSuccess: true, error: null);

    public static Result Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result(isSuccess: false, error: error);
    }

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(T value)
        : base(isSuccess: true, error: null)
    {
        _value = value;
    }

    private Result(Error error)
        : base(isSuccess: false, error: error)
    {
    }

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot access the value of a failed result.");

    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Result<T> uses explicit factory methods for clarity.")]
    public static Result<T> Success(T value) => new(value);

    [SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Result<T> uses explicit factory methods for clarity.")]
    public static new Result<T> Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(error);
    }
}
