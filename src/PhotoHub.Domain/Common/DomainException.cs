namespace PhotoHub.Domain.Common;

public sealed class DomainException : Exception
{
    public string Code { get; }

    public DomainException()
        : base("A domain invariant was violated.")
    {
        Code = "domain.error";
    }

    public DomainException(string message)
        : base(message)
    {
        Code = "domain.error";
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = "domain.error";
    }

    public DomainException(string code, string message)
        : base(message)
    {
        Code = string.IsNullOrWhiteSpace(code) ? "domain.error" : code;
    }

    public DomainException(string code, string message, Exception? innerException)
        : base(message, innerException)
    {
        Code = string.IsNullOrWhiteSpace(code) ? "domain.error" : code;
    }
}
