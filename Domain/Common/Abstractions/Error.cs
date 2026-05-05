namespace Domain.Common.Abstractions;

public record Error(string Code, string Message)
{
    public static readonly Error None = new Error(string.Empty, string.Empty);
    public static readonly Error NullValue = new Error("Error.NullValue", "Null value was provided");
    public static readonly Error Listed = new("Error.Listed", "Errors listed");

    public static implicit operator Result(Error error) => Result.Failure(error);

    public Result toResult() => Result.Failure(this);
}
