using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sprouty.Application.DTOs.Sensors;
using Sprouty.Application.Interfaces;
using Sprouty.Infrastructure.Services;

namespace Sprouty.Api.BackgroundServices;

public sealed class SerialReadingPersistenceService : BackgroundService
{
    private readonly ILogger<SerialReadingPersistenceService> _logger;
    private readonly IConfiguration _configuration;
    private readonly ISensorReadingStore _readingStore;
    private readonly IServiceScopeFactory _scopeFactory;

    public SerialReadingPersistenceService(
        ILogger<SerialReadingPersistenceService> logger,
        IConfiguration configuration,
        ISensorReadingStore readingStore,
        IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _configuration = configuration;
        _readingStore = readingStore;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        bool enabled = bool.TryParse(
            _configuration["SerialIngestion:Enabled"],
            out bool isEnabled) && isEnabled;

        if (!enabled)
        {
            _logger.LogInformation("SerialReadingPersistenceService is disabled in configuration.");
            return;
        }

        _logger.LogInformation("Serial reading persistence service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Get the next reading from the queue.
                if (!_readingStore.TryDequeue(out var reading) || reading is null)
                {
                    await Task.Delay(250, stoppingToken);
                    continue;
                }

                var request = new AddSensorReadingRequestDto
                {
                    Moisture = reading.SoilPercent,
                    Temperature = reading.Temperature,
                    Humidity = reading.Humidity,
                    Light = reading.LdrRaw
                };

                using var scope = _scopeFactory.CreateScope();

                var sensorProcessingService =
                    scope.ServiceProvider.GetRequiredService<ISensorProcessingService>();

                await sensorProcessingService.AddDeviceReadingAsync(
                    reading.DeviceCode,
                    request);

                _logger.LogInformation(
                    "Persisted reading for Device {DeviceCode} -> Moisture: {Moisture}%, Temp: {Temp}, Hum: {Hum}, Light(Raw): {Light}",
                    reading.DeviceCode,
                    request.Moisture,
                    request.Temperature,
                    request.Humidity,
                    request.Light);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error persisting sensor reading from serial queue.");
            }
        }
    }
}