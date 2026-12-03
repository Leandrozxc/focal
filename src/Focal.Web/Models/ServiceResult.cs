namespace Focal.Web.Models;

public sealed class ServiceResult
{
    public bool Succeeded { get; private init; }
    public string? ErrorMessage { get; private init; }

    public static ServiceResult Ok() => new() { Succeeded = true };
    public static ServiceResult Fail(string errorMessage) => new() { Succeeded = false, ErrorMessage = errorMessage };
}

public sealed class ServiceResult<T>
{
    public bool Succeeded { get; private init; }
    public T? Value { get; private init; }
    public string? ErrorMessage { get; private init; }

    public static ServiceResult<T> Ok(T value) => new() { Succeeded = true, Value = value };
    public static ServiceResult<T> Fail(string errorMessage) => new() { Succeeded = false, ErrorMessage = errorMessage };
}
