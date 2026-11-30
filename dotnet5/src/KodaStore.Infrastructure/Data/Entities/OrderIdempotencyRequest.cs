namespace KodaStore.Infrastructure.Data.Entities;

public class OrderIdempotencyRequest
{
    private OrderIdempotencyRequest() { }

    public Guid UserId { get; private set; }
    public Guid Key { get; private set; }
    public string RequestHash { get; private set; }
    public string Status { get; private set; }
    public string? ResponseJson { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public OrderIdempotencyRequest(Guid userId, Guid key, string requestHash)
    {
        UserId = userId;
        Key = key;
        RequestHash = requestHash;

        Status = "Processing";
        CreatedAt = DateTimeOffset.Now;
    }

    public void Complete(string responseJson)
    {
        ResponseJson = responseJson;
        Status = "Completed";
        CompletedAt = DateTimeOffset.Now;
    }
}
