// StarCartel.Presentation: Unity katmani (MonoBehaviour, UI, input, animasyon).
// Oyun kurali icermez; sadece GameCore'u cagirir ve durumu gosterir. Faz 3'te doldurulacak.
using System.Runtime.CompilerServices;

// The PlayMode tests open the Game scene on a scenario (GameLaunch.Setup) without the main menu saving settings.
[assembly: InternalsVisibleTo("StarCartel.Tests.PlayMode")]

namespace StarCartel.Presentation
{
    internal static class AssemblyMarker { }
}
