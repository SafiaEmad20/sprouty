using Sprouty.Application.DTOs.Plants;
using Sprouty.Application.DTOs.Sensors;
using Sprouty.Application.Exceptions;
using Sprouty.Application.Services;
using Sprouty.Domain.Enums;
using Sprouty.Tests.Fakes;

namespace Sprouty.Tests
{
    public class PlantTests
    {
        [Fact]
        public async Task Creating_a_plant_also_creates_one_active_sensor()
        {
            var store = new TestStore();
            var user = store.AddUser();

            var plant = await store.PlantService().CreateAsync(user.Id, new CreatePlantRequestDto
            {
                PlantTypeId = TestStore.MintTypeId,
                Nickname = "  Minty  "
            });

            Assert.Equal("Minty", plant.Nickname);
            Assert.Equal("Mint", plant.PlantTypeNameEn);
            var sensor = Assert.Single(store.Sensors);
            Assert.Equal(SensorStatus.Active, sensor.Status);
            Assert.Equal(sensor.Id, plant.SensorId);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public async Task A_blank_nickname_is_rejected(string nickname)
        {
            var store = new TestStore();
            var user = store.AddUser();

            await Assert.ThrowsAsync<ValidationException>(() => store.PlantService().CreateAsync(user.Id,
                new CreatePlantRequestDto { PlantTypeId = TestStore.BasilTypeId, Nickname = nickname }));
        }

        [Fact]
        public async Task An_unknown_plant_type_is_rejected()
        {
            var store = new TestStore();
            var user = store.AddUser();

            await Assert.ThrowsAsync<ValidationException>(() => store.PlantService().CreateAsync(user.Id,
                new CreatePlantRequestDto { PlantTypeId = Guid.NewGuid(), Nickname = "Ghost" }));
        }

        [Fact]
        public async Task Users_only_see_their_own_plants()
        {
            var store = new TestStore();
            var (owner, plantId, _) = await store.AddUserWithPlantAsync();
            var stranger = store.AddUser("stranger@test.com");

            Assert.Empty(await store.PlantService().GetUserPlantsAsync(stranger.Id));
            Assert.Single(await store.PlantService().GetUserPlantsAsync(owner.Id));
            await Assert.ThrowsAsync<NotFoundException>(() => store.PlantService().GetByIdAsync(plantId, stranger.Id));
            await Assert.ThrowsAsync<NotFoundException>(() => store.PlantService().DeleteAsync(plantId, stranger.Id));
        }

        [Fact]
        public async Task Changing_the_plant_type_clears_readings_statuses_and_notifications()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            await store.PlantReadingService().AddReadingAsync(plantId, user.Id,
                new AddSensorReadingRequestDto { Moisture = 10, Temperature = 24, Humidity = 55, Light = 1638 });

            await store.PlantService().UpdateAsync(plantId, user.Id, new UpdatePlantRequestDto
            {
                PlantTypeId = TestStore.CactusTypeId,
                Nickname = "Spiky"
            });

            Assert.Empty(store.Readings);
            Assert.Empty(store.Statuses);
            Assert.Empty(store.Notifications);
            Assert.Single(store.Sensors);
        }

        [Fact]
        public async Task Renaming_only_keeps_the_history()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            await store.PlantReadingService().AddReadingAsync(plantId, user.Id,
                new AddSensorReadingRequestDto { Moisture = 10, Temperature = 24, Humidity = 55, Light = 1638 });

            var updated = await store.PlantService().UpdateAsync(plantId, user.Id, new UpdatePlantRequestDto
            {
                PlantTypeId = TestStore.BasilTypeId,
                Nickname = "New name"
            });

            Assert.Equal("New name", updated.Nickname);
            Assert.Single(store.Readings);
            Assert.Single(store.Notifications);
        }

        [Fact]
        public async Task Deleting_a_plant_removes_its_sensor_and_history()
        {
            var store = new TestStore();
            var (user, plantId, _) = await store.AddUserWithPlantAsync();
            await store.PlantReadingService().AddReadingAsync(plantId, user.Id,
                new AddSensorReadingRequestDto { Moisture = 10, Temperature = 24, Humidity = 55, Light = 1638 });

            await store.PlantService().DeleteAsync(plantId, user.Id);

            Assert.Empty(store.Plants);
            Assert.Empty(store.Sensors);
            Assert.Empty(store.Readings);
            Assert.Empty(store.Notifications);
        }

        [Fact]
        public async Task Search_my_plants_by_nickname_or_type()
        {
            var store = new TestStore();
            var (user, _, _) = await store.AddUserWithPlantAsync(); // "Basilio", Basil
            await store.PlantService().CreateAsync(user.Id, new CreatePlantRequestDto { PlantTypeId = TestStore.MintTypeId, Nickname = "Kitchen" });

            var byType = await store.PlantService().GetUserPlantsAsync(user.Id, "mnit");
            var byName = await store.PlantService().GetUserPlantsAsync(user.Id, "kitch");

            Assert.Equal("Kitchen", Assert.Single(byType).Nickname);
            Assert.Equal("Kitchen", Assert.Single(byName).Nickname);
        }
    }

    public class ImageUrlTests
    {
        [Theory]
        [InlineData("https://images.unsplash.com/photo-1.jpg")]
        [InlineData("http://example.com/a.png")]
        [InlineData("/images/basil.jpg")]
        [InlineData("/images/plants/peace-lily.webp")]
        [InlineData("/images/fallback.svg")]
        public void Valid_links_and_app_photos_are_accepted(string url)
        {
            Assert.Equal(url, PlantService.NormalizeImageUrl(url));
        }

        [Theory]
        [InlineData((string?)null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Blank_image_becomes_null(string? url)
        {
            Assert.Null(PlantService.NormalizeImageUrl(url));
        }

        [Theory]
        [InlineData("data:image/png;base64,iVBORw0KGgo=")]
        [InlineData("/images/../secret.jpg")]
        [InlineData("/images/virus.exe")]
        [InlineData("/images/")]
        [InlineData("ftp://example.com/a.jpg")]
        [InlineData("basil.jpg")]
        [InlineData("javascript:alert(1)")]
        public void Other_values_are_rejected(string url)
        {
            Assert.Throws<ValidationException>(() => PlantService.NormalizeImageUrl(url));
        }

        [Fact]
        public void Links_longer_than_500_characters_are_rejected()
        {
            var url = "https://example.com/" + new string('a', 490) + ".jpg";

            Assert.Throws<ValidationException>(() => PlantService.NormalizeImageUrl(url));
        }
    }
}
