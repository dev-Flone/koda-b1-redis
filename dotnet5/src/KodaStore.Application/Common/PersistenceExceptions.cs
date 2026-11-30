namespace KodaStore.Application.Common;

public sealed class UniqueConstraintViolationException(string message, Exception innerException) : Exception(message, innerException)
{
}

public sealed class DataConcurrencyException : Exception
{
    public DataConcurrencyException(string message, Exception innerException)
    : base(message, innerException) { }
}