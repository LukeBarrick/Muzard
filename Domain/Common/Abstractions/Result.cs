using Domain.Abstractions;

namespace Domain.Common.Abstractions;

public class Result
{
    protected internal Result(bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None ||
            !isSuccess && error == Error.None
          )
        {
            throw new InvalidOperationException("Invalid error.");
        }


        IsSuccess = isSuccess;
        IsFailure = !isSuccess;
        Error = error;
        _errors = new List<Error>();
    }

    protected internal Result(bool isSuccess, List<Error> errors)
    {
        if (
            isSuccess && errors.Count > 0 ||
            !isSuccess && errors.Count == 0)
        {
            throw new InvalidOperationException("Invalid error.");
        }

        IsSuccess = isSuccess;
        IsFailure = !isSuccess;
        _errors = errors;
        Error = Error.Listed;
    }

    public bool IsSuccess { get; private set; }
    public bool IsFailure { get; private set; }
    public Error Error { get; private set; }
    private List<Error> _errors;
    public IReadOnlyList<Error> Errors => _errors.AsReadOnly(); 

    public static Result Success() => new(true, Error.None);
    public static Result Failure(Error error) => new(false, error);
    public static Result Failure(List<Error> errors) => new(false, errors);
    public static Result<TValue> Success<TValue>(TValue value) => new(value, true, Error.None);
    public static Result<TValue> Failure<TValue>(Error error) => new(default, false, error);
    public static Result<TValue> Failure<TValue>(List<Error> errors) => new(default, false, errors);

    public override string ToString()
    {
        var isList = Error == Error.Listed;

        return isList ? $"Multiple Errors: {string.Join(", ", Errors.Select(x => x.Message + Environment.NewLine))}" : Error.Message;
    }
}
public class Result<TValue> : Result
{
    private readonly TValue? _value;
    protected internal Result(TValue? value, bool isSuccess, Error error)
        : base(isSuccess, error)
    {
        _value = value;
    }

    protected internal Result(TValue? value, bool isSuccess, List<Error> errors)
       : base(isSuccess, errors)
    {
        _value = value;
    }

    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("The value of a failure result cannot be accessed");

    public static implicit operator Result<TValue>(TValue? value) =>
        value is not null ? Success(value) : Failure<TValue>(Error.NullValue);
}