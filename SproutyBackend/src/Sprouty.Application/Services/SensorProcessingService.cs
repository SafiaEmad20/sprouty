
using Sprouty.Application.Common;
using Sprouty.Application.DTOs.Readings;
using Sprouty.Application.DTOs.Sensors;
using Sprouty.Application.Interfaces;
using Sprouty.Domain.Entities;
using Sprouty.Domain.Enums;
using Sprouty.Application.Exceptions;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Sprouty.Application.Services
{
    public class SensorProcessingService : ISensorProcessingService
    {
        private readonly ISensorProcessingRepository _repository;

        private readonly INotificationService _notificationService;

        public SensorProcessingService(
             ISensorProcessingRepository repository,
             INotificationService notificationService)
        {
            _repository = repository;
            _notificationService = notificationService;
        }


        public async Task<SensorReadingResponseDto> AddReadingAsync(Guid sensorId,AddSensorReadingRequestDto request)
        {
            var sensor = await _repository.GetSensorWithLatestReadingAsync(sensorId);

            if (sensor == null)
                throw new NotFoundException("Sensor not found.");

            if (sensor.Status == SensorStatus.Offline)
                throw new SensorOfflineException("Sensor is offline.");

            // The controller already rejects missing values (400); this also protects other callers.
            if (request.Moisture is not double moisture ||
                request.Temperature is not double temperature ||
                request.Humidity is not double humidity ||
                request.Light is not double light)
            {
                throw new ValidationException("Moisture, temperature, humidity and light are all required.");
            }

            if (!double.IsFinite(moisture) ||
                !double.IsFinite(temperature) ||
                !double.IsFinite(humidity) ||
                !double.IsFinite(light))
            {
                throw new ValidationException("Sensor readings must contain valid finite numbers.");
            }

            if (moisture < 0 || moisture > 100)
                throw new ValidationException("Moisture must be between 0 and 100.");

            if (humidity < 0 || humidity > 100)
                throw new ValidationException("Humidity must be between 0 and 100.");

            if (temperature < -40 || temperature > 85)
                throw new ValidationException("Temperature must be between -40 and 85.");

            if (light < 0 || light > 4095)
                throw new ValidationException("Light must be between 0 and 4095.");

            var reading = new SensorReading
            {
                Id = Guid.NewGuid(),
                SensorId = sensorId,
                Moisture = moisture,
                Temperature = temperature,
                Humidity = humidity,
                Light = light,
                RecordedAt = DateTime.UtcNow
            };

            // آخر مرة الـSensor بعت فيها قراءة (بيتحفظ مع القراءة في نفس الـSaveChanges)
            sensor.LastSeenAt = reading.RecordedAt;

            await _repository.AddSensorReadingAsync(reading);

            return new SensorReadingResponseDto
            {
                Id = reading.Id,
                SensorId = reading.SensorId,
                Moisture = reading.Moisture,
                Temperature = reading.Temperature,
                Humidity = reading.Humidity,
                Light = reading.Light,
                LightLevel = LightLevel.ForDisplay(reading.Light),
                RecordedAt = reading.RecordedAt
            };
        }

        public async Task<PlantStatusResponseDto> AddDeviceReadingAsync( string deviceCode, AddSensorReadingRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(deviceCode))
                throw new DeviceUnauthorizedException();

            var sensor = await _repository.GetSensorByDeviceCodeAsync(
                deviceCode.Trim());

            if (sensor == null)
                throw new DeviceUnauthorizedException();

            await AddReadingAsync(sensor.Id, request);

            return await ProcessReadingAsync(sensor.Id);
        }


        public async Task<PlantStatusResponseDto> ProcessReadingAsync(Guid sensorId)
        {
            var sensor = await _repository.GetSensorWithLatestReadingAsync(sensorId);

            if (sensor == null)
                throw new NotFoundException("Sensor not found.");

            if (sensor.Status == SensorStatus.Offline)
            {
                throw new SensorOfflineException("Sensor is offline.");
            }

            var reading = sensor.Readings.OrderByDescending(r => r.RecordedAt).FirstOrDefault();

            PlantStatus status;

            if (reading == null)
            {
                status = PlantStatus.NoData;
            }
            else
            {
                var requirement = sensor.Plant?.PlantType?.Requirement;

                if (requirement == null)
                {
                    throw new NotFoundException("Plant type requirements were not found.");
                }

                status = Evaluate(reading, requirement);
            }

            // الرسالة بصوت النبتة نفسها (first person)
            var message = PlantVoice.Message(status);

            var previousStatus = await _repository.GetLatestPlantStatusAsync(sensor.PlantId);

            var statusRecord = new PlantStatusRecord
            {
                Id = Guid.NewGuid(),
                PlantId = sensor.PlantId,
                StatusType = status,
                Message = message,
                ComputedAt = DateTime.UtcNow
            };

            await _repository.SavePlantStatusAsync(statusRecord);

            // منع تكرار الإشعارات: إشعار مشكلة بيتعمل بس لما الحالة تتغير لمشكلة جديدة.
            if (PlantVoice.IsProblem(status) &&
                (previousStatus == null || previousStatus.StatusType != status))
            {
                await _notificationService.CreateNotificationAsync(
                    sensor.PlantId,
                    PlantVoice.NotificationTitle(status),
                    message,
                    NotificationType.NeedsAttention);
            }
            // "Happy update": النبتة كانت عندها مشكلة ورجعت Healthy.
            else if (status == PlantStatus.Healthy &&
                     previousStatus != null &&
                     PlantVoice.IsProblem(previousStatus.StatusType))
            {
                await _notificationService.CreateNotificationAsync(
                    sensor.PlantId,
                    PlantVoice.RecoveryTitle,
                    PlantVoice.RecoveryMessage,
                    NotificationType.Info);
            }

            return new PlantStatusResponseDto
            {
                PlantId = statusRecord.PlantId,
                Status = statusRecord.StatusType,
                Message = statusRecord.Message,
                ComputedAt = statusRecord.ComputedAt
            };
        }

        // التأكد إن الجهاز اللي باعت القراءة هو الجهاز بتاع الـSensor ده (header X-Device-Code).
        public async Task VerifyDeviceCodeAsync(Guid sensorId, string? deviceCode)
        {
            var sensor = await _repository.GetSensorWithLatestReadingAsync(sensorId);

            if (sensor == null)
                throw new NotFoundException("Sensor not found.");

            if (string.IsNullOrWhiteSpace(deviceCode) ||
                !FixedTimeEquals(deviceCode.Trim(), sensor.DeviceCode))
            {
                throw new DeviceUnauthorizedException();
            }
        }

        // قواعد الحالة بالترتيب، وأول قاعدة تنطبق هي اللي بتكسب.
        // المقارنات strict: القيمة اللي على الحد بالظبط تعتبر Healthy.
        public static PlantStatus Evaluate(SensorReading reading, PlantRequirement requirement)
        {
            // LDR raw (0-4095, higher = darker) -> light percentage (0 = dark, 100 = bright)
            var lightLevel = LightLevel.FromRaw(reading.Light);

            if (reading.Moisture < requirement.MinMoisture) return PlantStatus.NeedsWater;
            if (reading.Moisture > requirement.MaxMoisture) return PlantStatus.OverWatered;
            if (reading.Temperature < requirement.MinTemperature) return PlantStatus.TooCold;
            if (reading.Temperature > requirement.MaxTemperature) return PlantStatus.TooHot;
            if (reading.Humidity < requirement.MinHumidity) return PlantStatus.AirTooDry;
            if (reading.Humidity > requirement.MaxHumidity) return PlantStatus.AirTooHumid;
            if (lightLevel < requirement.MinLight) return PlantStatus.NeedsLight;

            return PlantStatus.Healthy;
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            var left = Encoding.UTF8.GetBytes(a);
            var right = Encoding.UTF8.GetBytes(b);

            return CryptographicOperations.FixedTimeEquals(left, right);
        }


    }
}
