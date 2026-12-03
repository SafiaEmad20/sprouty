using System.IO.Ports;
using System.Text.Json;
using Sprouty.Infrastructure.Services;

namespace Sprouty.Api.BackgroundServices;

public sealed class SerialSensorReaderService : BackgroundService
{
    private readonly ILogger<SerialSensorReaderService> _logger;
    private readonly IConfiguration _configuration;
    private readonly ISensorReadingStore _readingStore;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public SerialSensorReaderService(
        ILogger<SerialSensorReaderService> logger,
        IConfiguration configuration,
        ISensorReadingStore readingStore)
    {
        _logger = logger;
        _configuration = configuration;
        _readingStore = readingStore;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // "SerialPort:Enabled": false turns the USB reader off (no ESP32 plugged in, or using Wi-Fi/HTTP).
        if (!_configuration.GetValue("SerialPort:Enabled", true))
        {
            _logger.LogInformation("Serial reader is disabled (SerialPort:Enabled = false).");
            return;
        }

        string portName = _configuration["SerialPort:PortName"] ?? "COM3";
        int baudRate = int.TryParse(_configuration["SerialPort:BaudRate"], out int b) ? b : 115200;
        int readTimeout = int.TryParse(_configuration["SerialPort:ReadTimeoutMs"], out int t) ? t : 5000;

        // Log the "port not available" problem once, not every few seconds.
        bool portErrorLogged = false;
        var retryDelay = TimeSpan.FromSeconds(10);

        while (!stoppingToken.IsCancellationRequested)
        {
            using var serialPort = new SerialPort(portName, baudRate)
            {
                NewLine = "\n",
                ReadTimeout = readTimeout
            };

            try
            {
                serialPort.Open();
                portErrorLogged = false;
                _logger.LogInformation("Opened serial port {PortName} at {BaudRate} baud.", portName, baudRate);

                while (!stoppingToken.IsCancellationRequested && serialPort.IsOpen)
                {
                    string? line;
                    try
                    {
                        line = await Task.Run(() => serialPort.ReadLine(), stoppingToken);
                    }
                    catch (TimeoutException)
                    {
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    string trimmed = line.Trim();
                    if (!trimmed.StartsWith('{'))
                        continue;

                    try
                    {
                        var dto = JsonSerializer.Deserialize<SensorReadingDto>(trimmed, JsonOptions);

                        if (dto is not null &&
                            !string.IsNullOrWhiteSpace(dto.DeviceCode) &&
                            !double.IsNaN(dto.Temperature) && !double.IsInfinity(dto.Temperature) &&
                            !double.IsNaN(dto.Humidity) && !double.IsInfinity(dto.Humidity))
                        {
                            dto.DeviceCode = dto.DeviceCode.Trim();

                            dto.LightLevel = Math.Clamp(dto.LightLevel, 0, 100);
                            dto.SoilPercent = Math.Clamp(dto.SoilPercent, 0, 100);

                            _readingStore.Update(dto);
                            _logger.LogInformation(
                                "Sensor reading updated -> Temp: {Temp}, Hum: {Hum}, Light: {Light}% (LDR: {Ldr}), Soil: {SoilPct}% (Raw: {SoilRaw})",
                                dto.Temperature, dto.Humidity, dto.LightLevel, dto.LdrRaw, dto.SoilPercent, dto.SoilRaw);
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogWarning(ex, "Failed to parse JSON line: {Line}", trimmed);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (!portErrorLogged)
                {
                    _logger.LogWarning(
                        "Serial port {PortName} is not available ({Reason}). Retrying every {Seconds} s. " +
                        "Set \"SerialPort:Enabled\": false if no ESP32 is connected by USB.",
                        portName, ex.Message, retryDelay.TotalSeconds);
                    portErrorLogged = true;
                }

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
    }
}