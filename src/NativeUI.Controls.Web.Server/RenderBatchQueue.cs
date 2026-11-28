namespace NativeUI.Controls.Web.Server;

/// <summary>
/// Tracks unacknowledged render batches for a server-rendered session and enforces backpressure.
/// </summary>
internal sealed class RenderBatchQueue
{
    private readonly Queue<(long BatchId, byte[] Payload)> _unacknowledged = new();
    private readonly int _capacity;
    private long _nextBatchId = 1;

    /// <summary>
    /// Initializes a new instance of the <see cref="RenderBatchQueue"/> class with the given <paramref name="capacity"/>.
    /// </summary>
    public RenderBatchQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
    }

    /// <summary>
    /// Gets whether the number of unacknowledged batches has reached capacity.
    /// </summary>
    public bool IsFull => _unacknowledged.Count >= _capacity;

    /// <summary>
    /// Gets the current number of unacknowledged batches.
    /// </summary>
    public int Count => _unacknowledged.Count;

    /// <summary>
    /// Assigns the next batch number to <paramref name="payload"/> and records it until acknowledged.
    /// </summary>
    public (long BatchId, byte[] Payload) Enqueue(byte[] payload)
    {
        (long BatchId, byte[] Payload) batch = (_nextBatchId++, payload);
        _unacknowledged.Enqueue(batch);
        return batch;
    }

    /// <summary>
    /// Removes every batch up to and including <paramref name="batchId"/>.
    /// </summary>
    public void Acknowledge(long batchId)
    {
        while (_unacknowledged.TryPeek(out (long BatchId, byte[] Payload) batch) && batch.BatchId <= batchId)
        {
            _unacknowledged.Dequeue();
        }
    }

    /// <summary>
    /// Gets the unacknowledged batches in send order.
    /// </summary>
    public IEnumerable<(long BatchId, byte[] Payload)> Unacknowledged => _unacknowledged;
}
