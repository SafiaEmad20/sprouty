using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sprouty.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Sprouty.Infrastructure.Persistence.Configurations
{
    
    public class PlantRequirementConfiguration : IEntityTypeConfiguration<PlantRequirement>
    {
        public void Configure(EntityTypeBuilder<PlantRequirement> b)
        {
            b.ToTable("plant_requirements");
            b.HasKey(x => x.Id);

            b.Property(x => x.PlantTypeId).IsRequired();
            b.Property(x => x.MinMoisture).IsRequired();
            b.Property(x => x.MaxMoisture).IsRequired();
            b.Property(x => x.MinTemperature).IsRequired();
            b.Property(x => x.MaxTemperature).IsRequired();
            b.Property(x => x.MinHumidity).IsRequired();
            b.Property(x => x.MaxHumidity).IsRequired();
            b.Property(x => x.MinLight).IsRequired();
            b.Property(x => x.MaxLight).IsRequired();

            b.HasOne(x => x.PlantType)
             .WithOne(t => t.Requirement)
             .HasForeignKey<PlantRequirement>(x => x.PlantTypeId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => x.PlantTypeId).IsUnique();

            // TEMPORARY light ranges (relative 0-100 scale). Need real calibration.
            b.HasData(
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000001"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000001"),
                    MinMoisture = 40,
                    MaxMoisture = 70,
                    MinTemperature = 18,
                    MaxTemperature = 30,
                    MinHumidity = 40,
                    MaxHumidity = 70,
                    MinLight = 40,
                    MaxLight = 90
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000002"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000002"),
                    MinMoisture = 50,
                    MaxMoisture = 80,
                    MinTemperature = 15,
                    MaxTemperature = 27,
                    MinHumidity = 40,
                    MaxHumidity = 70,
                    MinLight = 30,
                    MaxLight = 80
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000003"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000003"),
                    MinMoisture = 40,
                    MaxMoisture = 70,
                    MinTemperature = 15,
                    MaxTemperature = 28,
                    MinHumidity = 40,
                    MaxHumidity = 60,
                    MinLight = 50,
                    MaxLight = 100
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000004"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000004"),
                    MinMoisture = 30,
                    MaxMoisture = 70,
                    MinTemperature = 15,
                    MaxTemperature = 30,
                    MinHumidity = 30,
                    MaxHumidity = 70,
                    MinLight = 20,
                    MaxLight = 80
                },

                // v1.3 plant library: 05 Rosemary, 06 Parsley, 07 Aloe vera, 08 Cactus,
                // 09 Snake plant, 10 Pothos, 11 Peace lily, 12 Rose.
                // Approximate ranges from general care guidance; light is provisional until the LDR is calibrated.
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000005"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000005"),
                    MinMoisture = 25,
                    MaxMoisture = 55,
                    MinTemperature = 15,
                    MaxTemperature = 30,
                    MinHumidity = 30,
                    MaxHumidity = 60,
                    MinLight = 50,
                    MaxLight = 100
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000006"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000006"),
                    MinMoisture = 45,
                    MaxMoisture = 75,
                    MinTemperature = 12,
                    MaxTemperature = 26,
                    MinHumidity = 40,
                    MaxHumidity = 70,
                    MinLight = 40,
                    MaxLight = 90
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000007"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000007"),
                    MinMoisture = 10,
                    MaxMoisture = 35,
                    MinTemperature = 15,
                    MaxTemperature = 32,
                    MinHumidity = 20,
                    MaxHumidity = 50,
                    MinLight = 50,
                    MaxLight = 100
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000008"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000008"),
                    MinMoisture = 5,
                    MaxMoisture = 30,
                    MinTemperature = 15,
                    MaxTemperature = 35,
                    MinHumidity = 10,
                    MaxHumidity = 45,
                    MinLight = 60,
                    MaxLight = 100
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000009"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000009"),
                    MinMoisture = 15,
                    MaxMoisture = 45,
                    MinTemperature = 15,
                    MaxTemperature = 30,
                    MinHumidity = 30,
                    MaxHumidity = 60,
                    MinLight = 15,
                    MaxLight = 80
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000010"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000010"),
                    MinMoisture = 35,
                    MaxMoisture = 65,
                    MinTemperature = 17,
                    MaxTemperature = 30,
                    MinHumidity = 40,
                    MaxHumidity = 70,
                    MinLight = 20,
                    MaxLight = 70
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000011"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000011"),
                    MinMoisture = 45,
                    MaxMoisture = 75,
                    MinTemperature = 17,
                    MaxTemperature = 28,
                    MinHumidity = 50,
                    MaxHumidity = 80,
                    MinLight = 20,
                    MaxLight = 60
                },
                new PlantRequirement
                {
                    Id = Guid.Parse("b1000000-0000-0000-0000-000000000012"),
                    PlantTypeId = Guid.Parse("a1000000-0000-0000-0000-000000000012"),
                    MinMoisture = 40,
                    MaxMoisture = 70,
                    MinTemperature = 15,
                    MaxTemperature = 28,
                    MinHumidity = 40,
                    MaxHumidity = 70,
                    MinLight = 60,
                    MaxLight = 100
                });
        }
    }
}
