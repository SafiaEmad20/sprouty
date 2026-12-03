using Sprouty.Application.Common;
using Sprouty.Application.Services;
using Sprouty.Domain.Entities;
using Sprouty.Domain.Enums;

namespace Sprouty.Tests
{
    // Basil ranges: moisture 40-70, temperature 18-30, humidity 40-70, light 40-90 (%).
    public class StatusEngineTests
    {
        private static readonly PlantRequirement Basil = new()
        {
            MinMoisture = 40, MaxMoisture = 70,
            MinTemperature = 18, MaxTemperature = 30,
            MinHumidity = 40, MaxHumidity = 70,
            MinLight = 40, MaxLight = 90
        };

        // light is RAW (0-4095, higher = darker): 1638 ≈ 60 %, 3500 ≈ 14.5 %
        private static SensorReading Reading(double moisture, double temperature, double humidity, double light) =>
            new() { Moisture = moisture, Temperature = temperature, Humidity = humidity, Light = light };

        [Theory]
        [InlineData(55.0, 24.0, 55.0, 1638.0, PlantStatus.Healthy)]
        [InlineData(20.0, 24.0, 55.0, 1638.0, PlantStatus.NeedsWater)]
        [InlineData(90.0, 24.0, 55.0, 1638.0, PlantStatus.OverWatered)]
        [InlineData(55.0, 10.0, 55.0, 1638.0, PlantStatus.TooCold)]
        [InlineData(55.0, 38.0, 55.0, 1638.0, PlantStatus.TooHot)]
        [InlineData(55.0, 24.0, 20.0, 1638.0, PlantStatus.AirTooDry)]
        [InlineData(55.0, 24.0, 90.0, 1638.0, PlantStatus.AirTooHumid)]
        [InlineData(55.0, 24.0, 55.0, 3500.0, PlantStatus.NeedsLight)]
        public void Evaluate_returns_the_expected_status(
            double moisture, double temperature, double humidity, double light, PlantStatus expected)
        {
            var status = SensorProcessingService.Evaluate(Reading(moisture, temperature, humidity, light), Basil);

            Assert.Equal(expected, status);
        }

        [Fact]
        public void Moisture_is_checked_before_temperature_first_match_wins()
        {
            // dry AND hot AND dark: water comes first
            var status = SensorProcessingService.Evaluate(Reading(10, 40, 10, 4000), Basil);

            Assert.Equal(PlantStatus.NeedsWater, status);
        }

        [Fact]
        public void Temperature_is_checked_before_humidity()
        {
            var status = SensorProcessingService.Evaluate(Reading(55, 40, 10, 1638), Basil);

            Assert.Equal(PlantStatus.TooHot, status);
        }

        [Fact]
        public void Values_exactly_on_the_limits_are_healthy()
        {
            Assert.Equal(PlantStatus.Healthy, SensorProcessingService.Evaluate(Reading(40, 18, 40, 1638), Basil));
            Assert.Equal(PlantStatus.Healthy, SensorProcessingService.Evaluate(Reading(70, 30, 70, 1638), Basil));
        }

        [Fact]
        public void Very_bright_light_is_not_reported_because_only_minimum_light_is_checked()
        {
            // raw 0 = 100 % light, above MaxLight 90, still Healthy (there is no TooMuchLight status)
            var status = SensorProcessingService.Evaluate(Reading(55, 24, 55, 0), Basil);

            Assert.Equal(PlantStatus.Healthy, status);
        }
    }

    public class LightLevelTests
    {
        [Theory]
        [InlineData(0.0, 100.0)]
        [InlineData(4095.0, 0.0)]
        [InlineData(1638.0, 60.0)]
        public void ForDisplay_converts_raw_ldr_to_percentage(double raw, double expectedPercent)
        {
            Assert.Equal(expectedPercent, LightLevel.ForDisplay(raw), 1);
        }

        [Fact]
        public void Values_outside_the_raw_range_are_clamped()
        {
            Assert.Equal(100.0, LightLevel.FromRaw(-50));
            Assert.Equal(0.0, LightLevel.FromRaw(5000));
        }
    }

    public class PlantVoiceTests
    {
        [Theory]
        [InlineData(PlantStatus.NoData)]
        [InlineData(PlantStatus.Healthy)]
        [InlineData(PlantStatus.NeedsWater)]
        [InlineData(PlantStatus.OverWatered)]
        [InlineData(PlantStatus.TooHot)]
        [InlineData(PlantStatus.TooCold)]
        [InlineData(PlantStatus.NeedsLight)]
        [InlineData(PlantStatus.AirTooDry)]
        [InlineData(PlantStatus.AirTooHumid)]
        public void Every_status_has_a_first_person_message_without_numbers(PlantStatus status)
        {
            var message = PlantVoice.Message(status);

            Assert.False(string.IsNullOrWhiteSpace(message));
            Assert.DoesNotContain(message, char.IsDigit);
            Assert.True(message.Contains("I'm") || message.Contains(" me") || message.Contains("My") || message.Contains("I "),
                $"Not first person: {message}");
        }

        [Fact]
        public void Needs_water_message_matches_the_product_example()
        {
            Assert.Equal("I'm a little thirsty. Could I have some water?", PlantVoice.Message(PlantStatus.NeedsWater));
        }

        [Fact]
        public void Only_real_problems_are_problems()
        {
            Assert.False(PlantVoice.IsProblem(PlantStatus.Healthy));
            Assert.False(PlantVoice.IsProblem(PlantStatus.NoData));
            Assert.True(PlantVoice.IsProblem(PlantStatus.NeedsWater));
            Assert.Equal("Water needed", PlantVoice.NotificationTitle(PlantStatus.NeedsWater));
        }
    }
}
