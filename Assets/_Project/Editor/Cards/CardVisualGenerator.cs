using System.Collections.Generic;
using System.IO;
using StarCartel.Presentation;
using UnityEditor;
using UnityEngine;

namespace StarCartel.EditorTools
{
    /// <summary>
    /// Generates one <see cref="CardVisual"/> per Card Definition id from the deck factory, plus the
    /// <see cref="CardVisualLibrary"/> that lists them: Star Cartel → Cards → Generate Card Visuals. Safe to re-run:
    /// existing assets keep their edited texts, colour and icon; only empty texts are filled from the defaults.
    /// </summary>
    public static class CardVisualGenerator
    {
        public const string VisualsFolder = "Assets/_Project/Data/CardVisuals";
        public const string LibraryPath = VisualsFolder + "/CardVisualLibrary.asset";

        [MenuItem("Star Cartel/Cards/Generate Card Visuals", priority = 0)]
        public static void GenerateAll()
        {
            var library = Generate(VisualsFolder, LibraryPath);
            Debug.Log($"[Star Cartel] Card visuals ready: {library.Visuals.Count} in {VisualsFolder}");
        }

        public static CardVisualLibrary Generate(string folder, string libraryPath)
        {
            EnsureFolder(folder);

            var visuals = new List<CardVisual>();
            var ids = new HashSet<string>();
            foreach (var definition in CardVisualDefaults.DistinctDefinitions())
            {
                ids.Add(definition.Id);
                var defaults = CardVisualDefaults.For(definition);
                var path = $"{folder}/{definition.Id}.asset";
                var visual = AssetDatabase.LoadAssetAtPath<CardVisual>(path);

                if (visual == null)
                {
                    visual = ScriptableObject.CreateInstance<CardVisual>();
                    visual.Initialise(definition.Id, defaults.ThemeColour);
                    visual.Edit(defaults.DisplayName, defaults.RuleText, defaults.FullRuleText);
                    AssetDatabase.CreateAsset(visual, path);
                }
                else
                {
                    visual.Initialise(definition.Id, visual.ThemeColour);
                    visual.Edit(
                        Keep(visual.DisplayName, defaults.DisplayName),
                        Keep(visual.RuleText, defaults.RuleText),
                        Keep(visual.FullRuleText, defaults.FullRuleText));
                    EditorUtility.SetDirty(visual);
                }
                visuals.Add(visual);
            }

            var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>(libraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<CardVisualLibrary>();
                AssetDatabase.CreateAsset(library, libraryPath);
            }
            library.SetVisuals(visuals);
            EditorUtility.SetDirty(library);

            WarnAboutStaleVisuals(folder, ids);
            AssetDatabase.SaveAssets();
            return library;
        }

        private static string Keep(string edited, string fallback) => string.IsNullOrEmpty(edited) ? fallback : edited;

        private static void WarnAboutStaleVisuals(string folder, HashSet<string> ids)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(CardVisual), new[] { folder }))
            {
                var visual = AssetDatabase.LoadAssetAtPath<CardVisual>(AssetDatabase.GUIDToAssetPath(guid));
                if (visual != null && !ids.Contains(visual.CardId))
                    Debug.LogWarning($"[Star Cartel] No Card Definition has the id of this visual; delete it if it is unused: {AssetDatabase.GetAssetPath(visual)}", visual);
            }
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
