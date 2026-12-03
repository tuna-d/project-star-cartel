#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using StarCartel.GameCore;
using StarCartel.Interaction;
using StarCartel.Presentation;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace StarCartel.Tests
{
    public class CardTextLayoutTests
    {
        [UnityTest]
        public IEnumerator EntireDeck_TextFitsAtTableAndZoomSize()
        {
            var canvas = new GameObject("Card layout canvas", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var library = AssetDatabase.LoadAssetAtPath<CardVisualLibrary>("Assets/_Project/Data/CardVisuals/CardVisualLibrary.asset");
            var deck = DeckFactory.CreateDeck();
            Assert.AreEqual(106, deck.Count);
            try
            {
                foreach (var zoomed in new[] { false, true })
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<CardView>("Assets/_Project/Prefabs/Cards/" + (zoomed ? "CardZoomed" : "Card") + ".prefab");
                    var card = Object.Instantiate(prefab, canvas.transform);
                    var dualSizes = new HashSet<float>();
                    var tightestDualRow = float.PositiveInfinity;
                    var bodyOverflows = new List<string>();
                    foreach (var definition in deck)
                    {
                        card.Show(definition, library.Find(definition.Id));
                        Assert.IsFalse(card.GetComponentsInChildren<TMP_Text>().Any(t => t.name.StartsWith("Corner")),
                            definition.Id + " has no corner value");
                        var badge = card.transform.Find("CashBadge");
                        Assert.AreEqual(definition.Kind != CardKind.Money && definition.CashValue > 0, badge.gameObject.activeSelf, definition.Id + " pill visibility");
                        if (badge.gameObject.activeSelf)
                            Assert.AreEqual($"{definition.CashValue}<color=#{ColorUtility.ToHtmlStringRGB(CardPalette.ValueColour(definition.CashValue))}>" +
                                "<sprite=\"CutGem\" name=\"cut-gem\" tint=1></color>",
                                badge.Find("Value").GetComponent<TMP_Text>().text, definition.Id + " pill value");
                        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)card.transform);
                        Canvas.ForceUpdateCanvases();
                        var art = (RectTransform)card.transform.Find("Face/ArtFirst");
                        var plate = (RectTransform)card.transform.Find("Face/NamePlate");
                        var scale = zoomed ? 2f : 1f;
                        Assert.AreEqual(95.68f, CardView.ArtHeight, 0.001f, "Largest art height that leaves Orion's four-row Tax table intact");
                        Assert.AreEqual(CardView.ArtHeight * scale, art.rect.height, 0.01f, definition.Id + " fixed art height");
                        Assert.AreEqual(-CardView.ArtHeight * scale, plate.offsetMax.y, 0.01f, definition.Id + " fixed plate position");
                        Assert.AreEqual(30f * scale, plate.rect.height, 0.01f, definition.Id + " fixed plate height");
                        var body = (RectTransform)card.transform.Find("Face/Body");
                        if (body.gameObject.activeSelf && LayoutUtility.GetPreferredHeight(body) > body.rect.height + 0.1f)
                        {
                            var naturalTextHeight = body.GetComponentsInChildren<TMP_Text>()
                                .GroupBy(t => t.transform.parent.name == "Row" ? t.transform.parent.parent : t.transform.parent)
                                .Select(column => column.GroupBy(t => t.transform.parent)
                                    .Sum(row => row.Max(t => t.GetPreferredValues().y))).DefaultIfEmpty(0f).Max();
                            bodyOverflows.Add($"{definition.Id}: body needs {LayoutUtility.GetPreferredHeight(body):F2}px, " +
                                $"has {body.rect.height:F2}px; text alone {naturalTextHeight:F2}px");
                        }
                        foreach (var text in card.GetComponentsInChildren<TMP_Text>())
                        {
                            text.ForceMeshUpdate();
                            var context = $"{definition.Id}, zoomed={zoomed}, {text.transform.parent.name}/{text.name}: {text.text}";
                            var preferred = text.GetPreferredValues(text.text, text.rectTransform.rect.width, Mathf.Infinity);
                            Assert.LessOrEqual(preferred.x, text.rectTransform.rect.width + 0.1f, context + " width");
                            Assert.LessOrEqual(preferred.y, text.rectTransform.rect.height + 0.1f, context + " height");
                            Assert.IsFalse(text.isTextOverflowing, context);
                            if (text.name == "Name" || text.name == "NameSecond")
                            {
                                var dual = definition.Kind == CardKind.DualPlanet;
                                Assert.AreEqual((dual ? 11f : 13.5f) * scale, text.fontSize, 0.001f, context);
                                Assert.IsFalse(text.enableAutoSizing, context);
                                if (dual)
                                {
                                    Assert.AreEqual(0.3f * scale, text.characterSpacing, 0.001f, context);
                                    Assert.AreEqual(TextWrappingModes.NoWrap, text.textWrappingMode, context);
                                    Assert.AreEqual(1, text.textInfo.lineCount, context);
                                }
                            }
                            if (definition.Kind == CardKind.DualPlanet && text.transform.parent.name == "Row")
                            {
                                Assert.IsFalse(text.enableAutoSizing, context);
                                dualSizes.Add(text.fontSize);
                            }
                            if (text.name == "Rule") Assert.AreEqual(zoomed ? 31.2f : 20.4f, text.fontSize, 0.001f, context);
                            if (definition.Kind == CardKind.Planet && text.transform.parent.name == "Row")
                                Assert.AreEqual(zoomed ? 22.8f : 15.6f, text.fontSize, 0.001f, context);
                        }
                        if (definition.Kind == CardKind.Planet || definition.Kind == CardKind.DualPlanet)
                        {
                            var headings = card.transform.Find("Face/Body/TaxTables").GetComponentsInChildren<TMP_Text>()
                                .Count(t => t.name == "System");
                            Assert.AreEqual(definition.Kind == CardKind.DualPlanet ? 2 : 0, headings, definition.Id + " Tax headings");
                        }
                        if (definition.Kind == CardKind.DualPlanet)
                        {
                            var columns = card.transform.Find("Face/Body/TaxTables").Cast<Transform>()
                                .Where(t => t.gameObject.activeSelf).Cast<RectTransform>().ToArray();
                            Assert.AreEqual(2, columns.Length);
                            var left = new Vector3[4];
                            var right = new Vector3[4];
                            columns[0].GetWorldCorners(left);
                            columns[1].GetWorldCorners(right);
                            Assert.LessOrEqual(left[2].x, right[0].x, definition.Id + " columns overlap");
                            foreach (var row in card.GetComponentsInChildren<HorizontalLayoutGroup>().Where(g => g.name == "Row"))
                                tightestDualRow = Mathf.Min(tightestDualRow, ((RectTransform)row.transform).rect.width
                                    - row.GetComponentsInChildren<TMP_Text>().Sum(t => t.GetPreferredValues().x));
                        }
                    }
                    Assert.AreEqual(1, dualSizes.Count, "Every dual Planet uses one row size");
                    Assert.IsEmpty(bodyOverflows, "Card body content must stay above the ribbon/category: " + string.Join("; ", bodyOverflows));
                    if (!zoomed)
                    {
                        Assert.Less(dualSizes.Single(), 15.6f, "Dual rows use smaller text than single-system rows");
                        Assert.LessOrEqual(tightestDualRow, 0.6f, "Use the largest shared size that fits the widest row");
                    }
                    Object.Destroy(card.gameObject);
                }
            }
            finally { Object.Destroy(canvas); }
            yield return null;
        }
    }
}
#endif
