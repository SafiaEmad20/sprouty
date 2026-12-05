
using System.Text.Json;
using Sprouty.Api.Services;
using Sprouty.Infrastructure.Services;

namespace Sprouty.Api.BackgroundServices;

public sealed class SerialSensorReaderService : BackgroundService
{
    private readonly ILogger<SerialSensorReaderService> _logger;
    private readonly IConfiguration _configuration;
    private readonly ISensorReadingStore _readingStore;
    private readonly ISerialConnectionService _serialConnection;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public SerialSensorReaderService(
        ILogger<SerialSensorReaderService> logger,
        IConfiguration configuration,
        ISensorReadingStore readingStore,
        ISerialConnectionService serialConnection)
    {
        _logger = logger;
        _configuration = configuration;
        _readingStore = readingStore;
        _serialConnection = serialConnection;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        if (!_configuration.GetValue("SerialPort:Enabled", true))
        {
            _logger.LogInformation(
                "Serial reader is disabled.");

            return;
        }

        bool portErrorLogged = false;
        var retryDelay = TimeSpan.FromSeconds(10);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _serialConnection.Open();

                portErrorLogged = false;

                _logger.LogInformation(
                    "Serial connection opened successfully.");

                while (!stoppingToken.IsCancellationRequested &&
                       _serialConnection.IsOpen)
                {
                    string line;

                    try
                    {
                        line = await Task.Run(
                            () => _serialConnection.ReadLine(),
                            stoppingToken);
                    }
                    catch (TimeoutException)
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(line))
                        continue;


                    string trimmed = line.Trim();

                    // Handle ESP32 command responses first.
                    if (_serialConnection.TryHandleIncomingLine(trimmed))
                    {
                        _logger.LogInformation(
                            "Serial command response received: {Response}",
                            trimmed);

                        continue;
                    }

                    // Ignore non-JSON messages.
                    if (!trimmed.StartsWith('{'))
                        continue;

                    try
                    {
                        var dto =
                            JsonSerializer.Deserialize<SensorReadingDto>(
                                trimmed, JsonOptions);

                        if (dto is not null &&
                            !string.IsNullOrWhiteSpace(dto.DeviceCode) &&
                            !double.IsNaN(dto.Temperature) &&
                            !double.IsInfinity(dto.Temperature) &&
                            !double.IsNaN(dto.Humidity) &&
                            !double.IsInfinity(dto.Humidity))
                        {
                            dto.DeviceCode = dto.DeviceCode.Trim();

                            dto.LightLevel =
                                Math.Clamp(dto.LightLevel, 0, 100);

                            dto.SoilPercent =
                                Math.Clamp(dto.SoilPercent, 0, 100);

                            _readingStore.Update(dto);

                            _logger.LogInformation(
                                "Sensor reading updated -> Temp: {Temp}, Hum: {Hum}, Light: {Light}% (LDR: {Ldr}), Soil: {SoilPct}% (Raw: {SoilRaw})",
                                dto.Temperature,
                                dto.Humidity,
                                dto.LightLevel,
                                dto.LdrRaw,
                                dto.SoilPercent,
                                dto.SoilRaw);
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogWarning(
                            ex,
                            "Failed to parse JSON line: {Line}",
                            trimmed);
                    }
                }
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (!portErrorLogged)
                {
                    _logger.LogWarning(
                        "Serial connection unavailable ({Reason}). Retrying every {Seconds} seconds.",
                        ex.Message,
                        retryDelay.TotalSeconds);

                    portErrorLogged = true;
                }

                _serialConnection.Close();

                try
                {
                    await Task.Delay(retryDelay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        _serialConnection.Close();

        _logger.LogInformation(
            "Serial reader stopped.");
    }
}