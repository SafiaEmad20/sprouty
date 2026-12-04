using Microsoft.AspNetCore.Mvc;
using Sprouty.Application.DTOs.Readings;
using Sprouty.Application.DTOs.Sensors;
using Sprouty.Application.Interfaces;

namespace Sprouty.Api.Controllers
{
    // Endpoints the ESP32 calls directly (no user JWT).
    // The device proves who it is with the sensor's code in the X-Device-Code header.
    [ApiController]
    [Route("api/[controller]")]
    public class SensorsController : ControllerBase
    {
        public const string DeviceCodeHeader = "X-Device-Code";

        private readonly ISensorProcessingService _sensorProcessingService;
        private readonly bool _requireDeviceCode;

        public SensorsController(
            ISensorProcessingService sensorProcessingService,
            IConfiguration configuration)
        {
            _sensorProcessingService = sensorProcessingService;

            // Default true. Set "Devices:RequireDeviceCode": false only for experiments.
            _requireDeviceCode = configuration.GetValue("Devices:RequireDeviceCode", true);
        }

        // Saves the reading AND computes the plant status (and notification) in one call.
        [HttpPost("{sensorId:guid}/readings")]
        public async Task<ActionResult<AddPlantReadingResponseDto>> AddReading(
            Guid sensorId,
            AddSensorReadingRequestDto request,
            [FromHeader(Name = DeviceCodeHeader)] string? deviceCode)
        {
            await VerifyDeviceAsync(sensorId, deviceCode);

            var reading = await _sensorProcessingService.AddReadingAsync(sensorId, request);
            var status = await _sensorProcessingService.ProcessReadingAsync(sensorId);

            return Ok(new AddPlantReadingResponseDto
            {
                Reading = reading,
                Status = status
            });
        }

        // Recomputes the status from the latest saved reading (kept for older firmware).
        [HttpPost("{sensorId:guid}/process")]
        public async Task<ActionResult<PlantStatusResponseDto>> ProcessReading(
            Guid sensorId,
            [FromHeader(Name = DeviceCodeHeader)] string? deviceCode)
        {
            await VerifyDeviceAsync(sensorId, deviceCode);

            var result = await _sensorProcessingService.ProcessReadingAsync(sensorId);

            return Ok(result);
        }

        private async Task VerifyDeviceAsync(Guid sensorId, string? deviceCode)
        {
            if (_requireDeviceCode)
            {
                await _sensorProcessingService.VerifyDeviceCodeAsync(sensorId, deviceCode);
            }
        }
    }
}
