using System.Collections.Concurrent;
using System.Text.Json.Serialization;

namespace Sprouty.Infrastructure.Services;

public sealed class SensorReadingDto
{
    [JsonPropertyName("deviceCode")]
    public string DeviceCode { get; set; } = string.Empty;

    [JsonPropertyName("temperature")]
    public double Temperature { get; set; }

    [JsonPropertyName("humidity")]
    public double Humidity { get; set; }

    [JsonPropertyName("ldrRaw")]
    public int LdrRaw { get; set; }

    [JsonPropertyName("lightLevel")]
    public int LightLevel { get; set; }

    [JsonPropertyName("soilRaw")]
    public int SoilRaw { get; set; }

    [JsonPropertyName("soilPercent")]
    public int SoilPercent { get; set; }

    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
}

public interface ISensorReadingStore
{
    bool TryDequeue(out SensorReadingDto? reading);
    void Update(SensorReadingDto reading);
}

public sealed class InMemorySensorReadingStore : ISensorReadingStore
{
    private const int MaxQueueSize = 1000;

    private readonly ConcurrentQueue<SensorReadingDto> _readings = new();
    private int _count;

    public void Update(SensorReadingDto reading)
    {
        reading.ReceivedAtUtc = DateTime.UtcNow;

        _readings.Enqueue(reading);
        int count = Interlocked.Increment(ref _count);

        while (count > MaxQueueSize && _readings.TryDequeue(out _))
        {
            count = Interlocked.Decrement(ref _count);
        }
    }

    public bool TryDequeue(out SensorReadingDto? reading)
    {
        if (_readings.TryDequeue(out var result))
        {
            Interlocked.Decrement(ref _count);
            reading = result;
            return true;
        }

        reading = null;
        return false;
    }
}