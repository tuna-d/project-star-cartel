using System.Collections.Generic;
using System.Linq;
using StarCartel.Presentation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Checks that a scene showing cards reaches every card's icon: it references the <see cref="CardVisualLibrary"/>,
    /// and each card with an icon has its sprite there. Without the library the cards are still drawn in their default
    /// colours but with no icon, which is how the v0.4 build shipped. Runs before every player build and fails it.
    /// </summary>
    public sealed class CardIconCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            var problems = EditorBuildSettings.scenes.Where(s => s.enabled).SelectMany(s => Problems(s.path)).ToList();
            if (problems.Count > 0)
                throw new BuildFailedException("[Star Cartel] Card icons missing; rebuild the scenes from their builders:\n" + string.Join("\n", problems));
        }

        /// <summary>What keeps the cards in <paramref name="scenePath"/> from showing their icons; empty when nothing does.</summary>
        public static List<string> Problems(string scenePath)
        {
            var problems = new List<string>();
            var dependencies = new HashSet<string>(AssetDatabase.GetDependencies(scenePath, true));
            if (!dependencies.Contains(CardPrefabBuilder.CardPath) && !dependencies.Contains(CardPrefabBuilder.ZoomedCardPath))
                return problems;

            if (!dependencies.Contains(CardVisualGenerator.LibraryPath))
            {
                problems.Add($"{scenePath} shows cards but does not reference {CardVisualGenerator.LibraryPath}.");
                return problems;
            }

            var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(CardVisualGenerator.LibraryPath);
            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                if (CardFace.IconOf(definition) == CardIcon.None) continue;
                var visual = library.Find(definition.Id);
                if (visual == null || visual.Icon == null)
                    problems.Add($"{definition.Id} has no icon in {CardVisualGenerator.LibraryPath}.");
            }
            return problems;
        }
    }
}
