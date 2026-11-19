namespace HumanitarianPlatform.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public DateTime CreatedAtUtc { get; protected set; } = DateTime.UtcNow;
}

/// <summary>Thrown when a business rule is violated. The API maps it to HTTP 409.</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
