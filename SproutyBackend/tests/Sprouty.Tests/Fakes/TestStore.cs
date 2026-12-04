using Sprouty.Application.Interfaces;
using Sprouty.Application.Services;
using Sprouty.Domain.Entities;
using Sprouty.Domain.Enums;

namespace Sprouty.Tests.Fakes
{
    // A tiny in-memory "database" for the tests.
    // The repositories below implement the same interfaces as the real EF Core repositories,
    // so the tests run the REAL Application services without SQL Server.
    public class TestStore
    {
        public static readonly Guid BasilTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000001");
        public static readonly Guid MintTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000002");
        public static readonly Guid FlowersTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000003");
        public static readonly Guid CactusTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000008");

        public List<User> Users { get; } = new();
        public List<PlantType> PlantTypes { get; } = new();
        public List<Plant> Plants { get; } = new();
        public List<Sensor> Sensors { get; } = new();
        public List<SensorReading> Readings { get; } = new();
        public List<PlantStatusRecord> Statuses { get; } = new();
        public List<Notification> Notifications { get; } = new();
        public List<PasswordResetToken> ResetTokens { get; } = new();

        public FakeEmailService Email { get; } = new();

        public TestStore()
        {
            AddType(BasilTypeId, "ريحان", "Basil", "أعشاب", 40, 70, 18, 30, 40, 70, 40, 90);
            AddType(MintTypeId, "نعناع", "Mint", "أعشاب", 50, 80, 15, 27, 40, 70, 30, 80);
            AddType(FlowersTypeId, "زهور", "Flowers", "زهور", 40, 70, 15, 28, 40, 60, 50, 100);
            AddType(CactusTypeId, "صبار", "Cactus", "نباتات عصارية", 5, 30, 15, 35, 10, 45, 60, 100);
        }

        private void AddType(Guid id, string ar, string en, string category,
            float minM, float maxM, float minT, float maxT, float minH, float maxH, float minL, float maxL)
        {
            var type = new PlantType { Id = id, NameAr = ar, NameEn = en, Category = category };
            type.Requirement = new PlantRequirement
            {
                Id = Guid.NewGuid(),
                PlantTypeId = id,
                PlantType = type,
                MinMoisture = minM, MaxMoisture = maxM,
                MinTemperature = minT, MaxTemperature = maxT,
                MinHumidity = minH, MaxHumidity = maxH,
                MinLight = minL, MaxLight = maxL
            };
            PlantTypes.Add(type);
        }

        // ---------- ready-made services wired to this store ----------

        public NotificationService NotificationService() => new(new FakeNotificationRepository(this));

        public SensorProcessingService SensorProcessingService() =>
            new(new FakeSensorProcessingRepository(this), NotificationService());

        public PlantService PlantService() =>
            new(new FakePlantRepository(this), new FakePlantTypeRepository(this));

        public PlantReadingService PlantReadingService() =>
            new(new FakePlantRepository(this), new FakePlantTypeRepository(this),
                new FakePlantReadingRepository(this), SensorProcessingService());

        public PlantTypeService PlantTypeService() => new(new FakePlantTypeRepository(this));

        public AuthService AuthService() =>
            new(new FakeUserRepository(this), new FakePasswordHasher(), new FakeJwtTokenService(),
                Email, new FakeLinkBuilder());

        // ---------- helpers ----------

        public User AddUser(string email = "owner@test.com")
        {
            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = "Owner",
                Email = email,
                PasswordHash = FakePasswordHasher.Hash("Password123")
            };
            Users.Add(user);
            return user;
        }

        public async Task<(User User, Guid PlantId, Sensor Sensor)> AddUserWithPlantAsync(Guid? typeId = null)
        {
            var user = AddUser($"owner{Users.Count}@test.com");
            var plant = await PlantService().CreateAsync(user.Id, new()
            {
                PlantTypeId = typeId ?? BasilTypeId,
                Nickname = "Basilio"
            });
            var sensor = Sensors.Single(s => s.PlantId == plant.Id);
            return (user, plant.Id, sensor);
        }

        internal void Link(Plant plant)
        {
            plant.PlantType = PlantTypes.Single(t => t.Id == plant.PlantTypeId);
            plant.User = Users.FirstOrDefault(u => u.Id == plant.UserId)!;
            plant.Sensors = Sensors.Where(s => s.PlantId == plant.Id).ToList();
        }
    }

    // ---------------- repositories ----------------

    public class FakePlantTypeRepository(TestStore store) : IPlantTypeRepository
    {
        public Task<IEnumerable<PlantType>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IEnumerable<PlantType>>(store.PlantTypes.ToList());

        public Task<PlantType?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(store.PlantTypes.FirstOrDefault(t => t.Id == id));
    }

    public class FakePlantRepository(TestStore store) : IPlantRepository
    {
        public Task<IEnumerable<Plant>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            var plants = store.Plants.Where(p => p.UserId == userId).OrderByDescending(p => p.AddedAt).ToList();
            plants.ForEach(store.Link);
            return Task.FromResult<IEnumerable<Plant>>(plants);
        }

        public Task<Plant?> GetByIdForUserAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
        {
            var plant = store.Plants.FirstOrDefault(p => p.Id == id && p.UserId == userId);
            if (plant is not null)
            {
                store.Link(plant);
            }
            return Task.FromResult(plant);
        }

        public Task AddAsync(Plant plant, CancellationToken cancellationToken = default)
        {
            store.Plants.Add(plant);
            store.Sensors.AddRange(plant.Sensors);
            return Task.CompletedTask;
        }

        public void Remove(Plant plant)
        {
            // Same as the database cascade: sensors, readings, statuses and notifications go too.
            var sensorIds = store.Sensors.Where(s => s.PlantId == plant.Id).Select(s => s.Id).ToList();
            store.Readings.RemoveAll(r => sensorIds.Contains(r.SensorId));
            store.Sensors.RemoveAll(s => s.PlantId == plant.Id);
            store.Statuses.RemoveAll(s => s.PlantId == plant.Id);
            store.Notifications.RemoveAll(n => n.PlantId == plant.Id);
            store.Plants.Remove(plant);
        }

        public Task RemoveHistoryAsync(Guid plantId, CancellationToken cancellationToken = default)
        {
            var sensorIds = store.Sensors.Where(s => s.PlantId == plantId).Select(s => s.Id).ToList();
            store.Readings.RemoveAll(r => sensorIds.Contains(r.SensorId));
            store.Statuses.RemoveAll(s => s.PlantId == plantId);
            store.Notifications.RemoveAll(n => n.PlantId == plantId);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    public class FakePlantReadingRepository(TestStore store) : IPlantReadingRepository
    {
        private IEnumerable<SensorReading> ReadingsOf(Guid plantId)
        {
            var sensorIds = store.Sensors.Where(s => s.PlantId == plantId).Select(s => s.Id).ToHashSet();
            return store.Readings.Where(r => sensorIds.Contains(r.SensorId));
        }

        // Ties (same clock tick) keep insertion order, so "latest" is always the last one added.
        public Task<List<SensorReading>> GetLatestReadingsAsync(Guid plantId, int limit, CancellationToken cancellationToken = default) =>
            Task.FromResult(ReadingsOf(plantId).OrderBy(r => r.RecordedAt).TakeLast(limit).ToList());

        public Task<SensorReading?> GetLatestReadingAsync(Guid plantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ReadingsOf(plantId).OrderBy(r => r.RecordedAt).LastOrDefault());

        public Task<PlantStatusRecord?> GetLatestStatusAsync(Guid plantId, CancellationToken cancellationToken = default) =>
            Task.FromResult(store.Statuses.Where(s => s.PlantId == plantId).OrderBy(s => s.ComputedAt).LastOrDefault());
    }

    public class FakeSensorProcessingRepository(TestStore store) : ISensorProcessingRepository
    {
        public Task<Sensor?> GetSensorWithLatestReadingAsync(Guid sensorId)
        {
            var sensor = store.Sensors.FirstOrDefault(s => s.Id == sensorId);
            if (sensor is null)
            {
                return Task.FromResult<Sensor?>(null);
            }

            var plant = store.Plants.Single(p => p.Id == sensor.PlantId);
            store.Link(plant);
            sensor.Plant = plant;

            var latest = store.Readings.Where(r => r.SensorId == sensorId).OrderBy(r => r.RecordedAt).LastOrDefault();
            sensor.Readings = latest is null ? new List<SensorReading>() : new List<SensorReading> { latest };

            return Task.FromResult<Sensor?>(sensor);
        }

        public Task<Sensor?> GetSensorByDeviceCodeAsync(string deviceCode)
        {
            var sensor = store.Sensors.FirstOrDefault(
                s => s.DeviceCode == deviceCode);

            return Task.FromResult(sensor);
        }

        public Task SavePlantStatusAsync(PlantStatusRecord statusRecord)
        {
            store.Statuses.Add(statusRecord);
            return Task.CompletedTask;
        }

        public Task AddSensorReadingAsync(SensorReading reading)
        {
            store.Readings.Add(reading);
            return Task.CompletedTask;
        }

        public Task<PlantStatusRecord?> GetLatestPlantStatusAsync(Guid plantId) =>
            Task.FromResult(store.Statuses.Where(s => s.PlantId == plantId).OrderBy(s => s.ComputedAt).LastOrDefault());
    }

    public class FakeNotificationRepository(TestStore store) : INotificationRepository
    {
        private Notification WithPlant(Notification n)
        {
            n.Plant = store.Plants.FirstOrDefault(p => p.Id == n.PlantId)!;
            return n;
        }

        private IEnumerable<Notification> OfUser(Guid userId) =>
            store.Notifications.Select(WithPlant).Where(n => n.Plant != null && n.Plant.UserId == userId);

        public Task<IEnumerable<Notification>> GetByUserIdAsync(Guid userId, bool unreadOnly = false, CancellationToken cancellationToken = default) =>
            Task.FromResult<IEnumerable<Notification>>(OfUser(userId).Where(n => !unreadOnly || !n.IsRead).OrderByDescending(n => n.CreatedAt).ToList());

        public Task<int> CountUnreadAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(OfUser(userId).Count(n => !n.IsRead));

        public Task<List<Notification>> GetUnreadByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(OfUser(userId).Where(n => !n.IsRead).ToList());

        public void Remove(Notification notification) => store.Notifications.Remove(notification);

        public Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            var n = store.Notifications.FirstOrDefault(x => x.Id == id);
            return Task.FromResult(n is null ? null : WithPlant(n));
        }

        public Task AddAsync(Notification notification, CancellationToken cancellationToken = default)
        {
            store.Notifications.Add(notification);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    public class FakeUserRepository(TestStore store) : IUserRepository
    {
        public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(store.Users.FirstOrDefault(u => u.Email == email));

        public Task AddAsync(User user, CancellationToken cancellationToken = default)
        {
            store.Users.Add(user);
            return Task.CompletedTask;
        }

        public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(store.Users.Any(u => u.Email == email));

        public Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(store.Users.Any(u => u.Id == userId));

        public Task AddResetTokenAsync(PasswordResetToken token, CancellationToken cancellationToken = default)
        {
            token.User = store.Users.Single(u => u.Id == token.UserId);
            store.ResetTokens.Add(token);
            return Task.CompletedTask;
        }

        public Task<PasswordResetToken?> GetResetTokenByHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
            Task.FromResult(store.ResetTokens.FirstOrDefault(t => t.TokenHash == tokenHash));

        public Task InvalidateResetTokensAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            foreach (var token in store.ResetTokens.Where(t => t.UserId == userId && t.UsedAt == null))
            {
                token.UsedAt = DateTime.UtcNow;
            }
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    // ---------------- other fakes ----------------

    public class FakePasswordHasher : IPasswordHasherService
    {
        public static string Hash(string password) => "HASH:" + password;
        public string HashPassword(string password) => Hash(password);
        public bool VerifyPassword(string hashedPassword, string providedPassword) => hashedPassword == Hash(providedPassword);
    }

    public class FakeJwtTokenService : IJwtTokenService
    {
        public (string Token, DateTime ExpiresAt) GenerateToken(User user) =>
            ($"token-for-{user.Id}", DateTime.UtcNow.AddMinutes(60));
    }

    public class FakeLinkBuilder : IAppLinkBuilder
    {
        public string PasswordResetLink(string token, string email) =>
            $"http://localhost:4200/reset-password?token={token}&email={email}";
    }

    public class FakeEmailService : IEmailService
    {
        public List<(string Email, string Link)> Sent { get; } = new();
        public bool Fail { get; set; }

        public Task SendPasswordResetEmailAsync(string email, string resetLink, CancellationToken cancellationToken = default)
        {
            if (Fail)
            {
                throw new InvalidOperationException("SMTP is down");
            }

            Sent.Add((email, resetLink));
            return Task.CompletedTask;
        }

        // token=XXXX&email=... -> XXXX
        public string LastToken()
        {
            var link = Sent.Last().Link;
            var start = link.IndexOf("token=", StringComparison.Ordinal) + "token=".Length;
            var end = link.IndexOf('&', start);
            return link[start..end];
        }
    }
}
