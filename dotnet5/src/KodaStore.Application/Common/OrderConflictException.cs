namespace KodaStore.Application.Common;

public sealed class OrderConflictException(string message) : Exception(message)
{
}
