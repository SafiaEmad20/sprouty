using Sprouty.Domain.Enums;

namespace Sprouty.Application.Common
{
    // "صوت النبتة": النبتة بتتكلم عن نفسها بجملة قصيرة وبسيطة (first person)،
    // من غير أرقام ومن غير ما تلوم صاحبها. ده اللي بيظهر في الـstatus وفي الإشعارات.
    public static class PlantVoice
    {
        public const string RecoveryTitle = "Feeling better";
        public const string RecoveryMessage = "I'm feeling better now. Thank you for taking care of me!";

        public static string Message(PlantStatus status) => status switch
        {
            PlantStatus.Healthy => "I'm happy and healthy. Everything feels just right!",
            PlantStatus.NeedsWater => "I'm a little thirsty. Could I have some water?",
            PlantStatus.OverWatered => "My soil is too wet. Let me dry out a bit before the next drink.",
            PlantStatus.TooHot => "It's a bit too warm for me here.",
            PlantStatus.TooCold => "Brr, I'm feeling a little cold.",
            PlantStatus.AirTooDry => "The air feels too dry for me.",
            PlantStatus.AirTooHumid => "The air is too damp for me.",
            PlantStatus.NeedsLight => "I need more light. Could you move me somewhere brighter?",
            _ => "I'm waiting for my first reading."
        };

        public static string NotificationTitle(PlantStatus status) => status switch
        {
            PlantStatus.NeedsWater => "Water needed",
            PlantStatus.OverWatered => "Too much water",
            PlantStatus.TooHot => "Too warm",
            PlantStatus.TooCold => "Too cold",
            PlantStatus.AirTooDry => "Dry air",
            PlantStatus.AirTooHumid => "Humid air",
            PlantStatus.NeedsLight => "More light needed",
            PlantStatus.Healthy => RecoveryTitle,
            _ => "Plant update"
        };

        public static bool IsProblem(PlantStatus status) =>
            status != PlantStatus.Healthy && status != PlantStatus.NoData;
    }
}
