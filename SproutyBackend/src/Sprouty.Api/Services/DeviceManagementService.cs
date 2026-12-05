using Sprouty.Application.Interfaces;

namespace Sprouty.Api.Services;

public sealed record DeviceConnectionResult(
    bool Success,
    string Message);

public interface IDeviceManagementService
{
    Task<DeviceConnectionResult> ConnectPlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default);
}

public sealed class DeviceManagementService : IDeviceManagementService
{
    private readonly IPlantService _plantService;
    private readonly ISerialConnectionService _serialConnection;
    private readonly ILogger<DeviceManagementService> _logger;
    private readonly IConfiguration _configuration;

    public DeviceManagementService(
        IPlantService plantService,
        ISerialConnectionService serialConnection,
        ILogger<DeviceManagementService> logger,
        IConfiguration configuration)
    {
        _plantService = plantService;
        _serialConnection = serialConnection;
        _logger = logger;
        _configuration = configuration;
    }

    public async Task<DeviceConnectionResult> ConnectPlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        // 1. Verify plant ownership and get its DeviceCode.
        var plant = await _plantService.GetByIdAsync(
            plantId,
            userId,
            cancellationToken);

        if (string.IsNullOrWhiteSpace(plant.DeviceCode))
        {
            return new DeviceConnectionResult(
                false,
                "This plant does not have a configured DeviceCode.");
        }

        string deviceCode = plant.DeviceCode.Trim();



        _logger.LogInformation(
            "Connecting ESP32 to Plant {PlantId} with DeviceCode {DeviceCode}",
            plantId,
            deviceCode);


        // 2. Make sure the shared serial connection is available.
        if (!_serialConnection.IsOpen)
        {
            return new DeviceConnectionResult(
                false,
                "ESP32 is not connected to the backend.");
        }

        // 3. Send the DeviceCode and wait for ESP32 acknowledgment.
        int timeoutSeconds = _configuration.GetValue<int>(
            "SerialPort:CommandTimeoutSeconds", 10);

        try
        {

            _logger.LogInformation(
                "Connecting ESP32 to Plant {PlantId} with DeviceCode {DeviceCode}",
                plantId,
                deviceCode);

            string response =
                await _serialConnection.SendCommandAndWaitForResponseAsync(
                    $"SET_DEVICE_CODE={deviceCode}",
                    TimeSpan.FromSeconds(timeoutSeconds),
                    cancellationToken);




            // 4. Verify the exact DeviceCode returned by ESP32.
            string expectedResponse = $"DEVICE_CODE_SET_OK:{deviceCode}";

            if (string.Equals(
                response,
                expectedResponse,
                StringComparison.Ordinal))
            {
                _logger.LogInformation(
                    "ESP32 successfully connected to Plant {PlantId} using DeviceCode {DeviceCode}.",
                    plantId,
                    deviceCode);

                return new DeviceConnectionResult(
                    true,
                    "ESP32 connected to the plant successfully.");
            }

            if (response.StartsWith(
                "DEVICE_CODE_SET_ERROR:",
                StringComparison.Ordinal))
            {
                _logger.LogWarning(
                    "ESP32 rejected DeviceCode {DeviceCode}. Response: {Response}",
                    deviceCode,
                    response);

                return new DeviceConnectionResult(
                    false,
                    response);
            }

            _logger.LogWarning(
                "Unexpected ESP32 response: {Response}",
                response);

            return new DeviceConnectionResult(
                false,
                "ESP32 returned an unexpected response.");
        }
        catch (TimeoutException)
        {
            _logger.LogWarning(
                "ESP32 did not acknowledge DeviceCode {DeviceCode} in time.",
                deviceCode);

            return new DeviceConnectionResult(
                false,
                "ESP32 did not respond before the timeout.");
        }
    }
}