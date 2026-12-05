using Sprouty.Application.Common;
using Sprouty.Application.DTOs.Sensors;
using Sprouty.Application.Exceptions;
using Sprouty.Domain.Enums;
using Sprouty.Tests.Fakes;

namespace Sprouty.Tests
{
    // The full path of a reading: validate -> save -> compute status -> notification (or not).
    public class ReadingFlowTests
    {
        private static AddSensorReadingRequestDto Healthy() => new() { Moisture = 55, Temperature = 24, Humidity = 55, Light = 1638 };
        private static AddSensorReadingRequestDto Dry() => new() { Moisture = 20, Temperature = 24, Humidity = 55, Light = 1638 };
        private static AddSensorReadingRequestDto Hot() => new() { Moisture = 55, Temperature = 38, Humidity = 55, Light = 1638 };

        [Fact]
        public async Task A_problem_reading_returns_the_plant_voice_and_creates_one_notification()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();

            var result = await store.PlantReadingService().AddReadingAsync(plantId, user.Id, Dry());

            Assert.Equal(PlantStatus.NeedsWater, result.Status.Status);
            Assert.Equal(PlantVoice.Message(PlantStatus.NeedsWater), result.Status.Message);
            Assert.Equal(60.0, result.Reading.LightLevel, 1);

            var notification = Assert.Single(store.Notifications);
            Assert.Equal("NeedsAttention", notification.Type);
            Assert.Equal("Water needed", notification.Title);
        }

        [Fact]
        public async Task The_same_problem_twice_does_not_spam_notifications()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            var service = store.PlantReadingService();

            await service.AddReadingAsync(plantId, user.Id, Dry());
            await service.AddReadingAsync(plantId, user.Id, Dry());
            await service.AddReadingAsync(plantId, user.Id, Dry());

            Assert.Single(store.Notifications);
            Assert.Equal(3, store.Statuses.Count);
        }

        [Fact]
        public async Task A_different_problem_creates_a_new_notification()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            var service = store.PlantReadingService();

            await service.AddReadingAsync(plantId, user.Id, Dry());
            await service.AddReadingAsync(plantId, user.Id, Hot());

            Assert.Equal(2, store.Notifications.Count);
        }

        [Fact]
        public async Task Going_from_a_problem_back_to_healthy_sends_a_happy_update()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            var service = store.PlantReadingService();

            await service.AddReadingAsync(plantId, user.Id, Dry());
            var result = await service.AddReadingAsync(plantId, user.Id, Healthy());

            Assert.Equal(PlantStatus.Healthy, result.Status.Status);
            var happy = store.Notifications.Last();
            Assert.Equal("Info", happy.Type);
            Assert.Equal(PlantVoice.RecoveryMessage, happy.Message);
        }

        [Fact]
        public async Task Healthy_readings_alone_create_no_notification()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            var service = store.PlantReadingService();

            await service.AddReadingAsync(plantId, user.Id, Healthy());
            await service.AddReadingAsync(plantId, user.Id, Healthy());

            Assert.Empty(store.Notifications);
        }

        [Fact]
        public async Task A_missing_value_is_rejected_and_nothing_is_saved()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            var request = Healthy();
            request.Humidity = null;

            await Assert.ThrowsAsync<ValidationException>(() => store.PlantReadingService().AddReadingAsync(plantId, user.Id, request));

            Assert.Empty(store.Readings);
            Assert.Empty(store.Statuses);
        }

        [Theory]
        [InlineData(150.0, 24.0, 55.0, 1638.0)]
        [InlineData(55.0, 24.0, -1.0, 1638.0)]
        [InlineData(55.0, 99.0, 55.0, 1638.0)]
        [InlineData(55.0, 24.0, 55.0, 5000.0)]
        [InlineData(double.NaN, 24.0, 55.0, 1638.0)]
        public async Task Out_of_range_or_invalid_values_are_rejected(double moisture, double temperature, double humidity, double light)
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            var request = new AddSensorReadingRequestDto { Moisture = moisture, Temperature = temperature, Humidity = humidity, Light = light };

            await Assert.ThrowsAsync<ValidationException>(() => store.PlantReadingService().AddReadingAsync(plantId, user.Id, request));

            Assert.Empty(store.Readings);
        }

        [Fact]
        public async Task An_offline_sensor_gives_SensorOfflineException()
        {
            var store = new TestStore();
            var (user, plantId, sensor) = await store.AddUserWithPlantAsync();
            sensor.Status = SensorStatus.Offline;

            await Assert.ThrowsAsync<SensorOfflineException>(() => store.PlantReadingService().AddReadingAsync(plantId, user.Id, Healthy()));
        }

        [Fact]
        public async Task Another_users_plant_is_not_found()
        {
            var store = new TestStore();
            var (_, plantId, _) = await store.AddUserWithPlantAsync();
            var stranger = store.AddUser("stranger@test.com");

            await Assert.ThrowsAsync<NotFoundException>(() => store.PlantReadingService().AddReadingAsync(plantId, stranger.Id, Healthy()));
            await Assert.ThrowsAsync<NotFoundException>(() => store.PlantReadingService().GetLatestAsync(plantId, stranger.Id));
        }

        [Fact]
        public async Task Latest_for_a_new_plant_has_no_reading_and_no_status_but_has_requirement()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();

            var latest = await store.PlantReadingService().GetLatestAsync(plantId, user.Id);

            Assert.Null(latest.Reading);
            Assert.Null(latest.Status);
            Assert.NotNull(latest.Requirement);
        }

        [Fact]
        public async Task Saving_a_reading_updates_the_sensor_last_seen_time()
        {
            var store = new TestStore();
            var (user, plantId, sensor) = await store.AddUserWithPlantAsync();

            await store.PlantReadingService().AddReadingAsync(plantId, user.Id, Healthy());

            Assert.NotNull(sensor.LastSeenAt);
        }

        [Fact]
        public async Task Readings_history_limit_must_be_between_1_and_1000()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();

            await Assert.ThrowsAsync<ValidationException>(() => store.PlantReadingService().GetReadingsAsync(plantId, user.Id, 0));
            await Assert.ThrowsAsync<ValidationException>(() => store.PlantReadingService().GetReadingsAsync(plantId, user.Id, 1001));
        }
    }

    public class DeviceCodeTests
    {
        [Fact]
        public async Task The_right_device_code_is_accepted()
        {
            var store = new TestStore();
            var (_, _, sensor) = await store.AddUserWithPlantAsync();

            await store.SensorProcessingService().VerifyDeviceCodeAsync(sensor.Id, sensor.DeviceCode);
        }

        [Theory]
        [InlineData((string?)null)]
        [InlineData("")]
        [InlineData("SPR-wrong")]
        public async Task A_missing_or_wrong_device_code_is_rejected(string? code)
        {
            var store = new TestStore();
            var (_, _, sensor) = await store.AddUserWithPlantAsync();

            await Assert.ThrowsAsync<DeviceUnauthorizedException>(() =>
                store.SensorProcessingService().VerifyDeviceCodeAsync(sensor.Id, code));
        }

        [Fact]
        public async Task An_unknown_sensor_is_not_found()
        {
            var store = new TestStore();

            await Assert.ThrowsAsync<NotFoundException>(() =>
                store.SensorProcessingService().VerifyDeviceCodeAsync(Guid.NewGuid(), "SPR-x"));
        }

        // USB serial path: the ESP32 JSON carries "deviceCode", and the reading goes to that sensor's plant.
        [Fact]
        public async Task A_serial_reading_is_routed_to_the_plant_that_owns_the_device_code()
        {
            var store = new TestStore();
            var (_, firstPlant, firstSensor) = await store.AddUserWithPlantAsync();
            var (_, secondPlant, secondSensor) = await store.AddUserWithPlantAsync(TestStore.MintTypeId);

            var status = await store.SensorProcessingService().AddDeviceReadingAsync(
                "  " + secondSensor.DeviceCode + " ",
                new AddSensorReadingRequestDto { Moisture = 20, Temperature = 22, Humidity = 55, Light = 1638 });

            Assert.Equal(secondPlant, status.PlantId);
            Assert.Equal(PlantStatus.NeedsWater, status.Status);
            Assert.Equal(secondSensor.Id, Assert.Single(store.Readings).SensorId);
            Assert.DoesNotContain(store.Readings, r => r.SensorId == firstSensor.Id);
            Assert.NotEqual(firstPlant, secondPlant);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("SPR-does-not-exist")]
        public async Task A_serial_reading_with_a_missing_or_unknown_device_code_is_rejected(string code)
        {
            var store = new TestStore();
            await store.AddUserWithPlantAsync();

            await Assert.ThrowsAsync<DeviceUnauthorizedException>(() => store.SensorProcessingService().AddDeviceReadingAsync(
                code, new AddSensorReadingRequestDto { Moisture = 20, Temperature = 22, Humidity = 55, Light = 1638 }));

            Assert.Empty(store.Readings);
        }

        [Fact]
        public async Task The_plant_response_shows_the_sensor_id_and_device_code()
        {
            var store = new TestStore();
            var (user, plantId, sensor) = await store.AddUserWithPlantAsync();

            var plant = await store.PlantService().GetByIdAsync(plantId, user.Id);

            Assert.Equal(sensor.Id, plant.SensorId);
            Assert.Equal(sensor.DeviceCode, plant.DeviceCode);
            Assert.StartsWith("SPR-", plant.DeviceCode);
        }
    }
}
