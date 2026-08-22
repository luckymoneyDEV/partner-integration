namespace PartnerIntegrationBff.Domain.Exceptions;

/// <summary>
/// Base type for domain invariant violations — programmer error, not partner error, since
/// partner-caused failures are rejected by validation before a domain object is constructed.
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message) : base(message)
    {
    }

    protected DomainException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
