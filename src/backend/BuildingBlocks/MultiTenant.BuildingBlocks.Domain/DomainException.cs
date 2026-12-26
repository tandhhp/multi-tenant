namespace MultiTenant.BuildingBlocks.Domain;

public class DomainException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }

    public DomainException(string code, string message, int statusCode = 400)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
    }
}

public sealed class NotFoundException(string code, string message)
    : DomainException(code, message, 404);

public sealed class ConflictException(string code, string message)
    : DomainException(code, message, 409);

public sealed class ForbiddenException(string code, string message)
    : DomainException(code, message, 403);
