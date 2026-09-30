using System.Collections.Generic;
using System.Linq;
using StarCartel.GameCore;
using StarCartel.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarCartel.Presentation
{
    /// <summary>
    /// Draws a <see cref="ScreenModel"/> on the Game scene: the opponents' compact panels along the top, the turn and
    /// piles in the middle, the viewer's Table and Vault above their hand along the bottom. Redraws everything on each
    /// call and holds no rules. The areas are laid out by Star Cartel → Build Game Scene.
    /// </summary>
    public sealed class ScreenRenderer : MonoBehaviour
    {
        private const float CardWidth = 200f;
        private const float CardHeight = 280f;
        private const float TableCardScale = 0.5f;
        private const float ChipWidth = 176f;
        private const float ChipHeight = 56f;
        private const float Gap = 12f;

        [Header("Cards")]
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private CardVisualLibrary library;

        [Header("Style")]
        [SerializeField] private TMP_FontAsset headingFont;
        [SerializeField] private TMP_FontAsset bodyFont;
        [SerializeField] private TMP_FontAsset boldFont;
        [SerializeField] private Sprite roundedSprite;

        [Header("Areas")]
        [SerializeField] private RectTransform opponentsArea;
        [SerializeField] private RectTransform tableArea;
        [SerializeField] private RectTransform vaultArea;
        [SerializeField] private RectTransform handArea;

        [Header("Middle")]
        [SerializeField] private TMP_Text turnText;
        [SerializeField] private TMP_Text playsText;
        [SerializeField] private TMP_Text pilesText;
        [SerializeField] private TMP_Text promptText;
        [SerializeField] private TMP_Text rejectionText;
        [SerializeField] private Button endTurnButton;

        public void Render(ScreenModel screen)
        {
            var view = screen.View;
            if (view == null) return;

            ShowMiddle(screen, view);
            ShowOpponents(screen, view);
            ShowTable(tableArea, $"{screen.NameOf(screen.Viewer)}'s Table", view, screen.Viewer);
            ShowVault(view, screen.Viewer);
            ShowHand(screen, view);
        }

        private void ShowMiddle(ScreenModel screen, PlayerView view)
        {
            turnText.text = $"{screen.NameOf(view.ActivePlayer)}'s turn";
            playsText.text = $"Plays left {view.PlaysLeft}";
            pilesText.text = $"Draw pile {view.DrawPileSize}\nDiscard pile {view.DiscardPileSize}";
            promptText.text = screen.Prompt;
            rejectionText.text = screen.Rejection ?? "";
            endTurnButton.interactable = screen.CanEndTurn;
        }

        /// <summary>One compact panel per opponent, in turn order from the viewer.</summary>
        private void ShowOpponents(ScreenModel screen, PlayerView view)
        {
            Ui.Clear(opponentsArea);
            var count = view.Tables.Count;
            var opponents = Enumerable.Range(1, count - 1).Select(i => new PlayerId((screen.Viewer.Index + i) % count)).ToList();
            var width = (opponentsArea.rect.width - Gap * (opponents.Count - 1)) / opponents.Count;
            var height = opponentsArea.rect.height;

            for (var i = 0; i < opponents.Count; i++)
            {
                var player = opponents[i];
                var panel = Ui.Panel(screen.NameOf(player), opponentsArea, CardPalette.Surface, roundedSprite);
                Ui.Place(panel.rectTransform, i * (width + Gap), 0f, width, height);
                if (player == view.ActivePlayer) Highlight(panel.gameObject, 3f);

                var name = Ui.Text("Name", panel.transform, headingFont, 22f, CardPalette.Text, TextAlignmentOptions.Left, screen.NameOf(player));
                name.fontStyle = FontStyles.UpperCase;
                Ui.Place(name.rectTransform, 16f, 10f, width - 32f, 30f);
                var stats = Ui.Text("Stats", panel.transform, bodyFont, 20f, CardPalette.TextMuted, TextAlignmentOptions.Left,
                    $"Hand {view.OpponentHandSizes[player]}    Vault {Prompts.Crystals(view.VaultValue(player))}");
                Ui.Place(stats.rectTransform, 16f, 42f, width - 32f, 26f);

                var perRow = Mathf.Max(1, Mathf.FloorToInt((width - 32f + 8f) / (ChipWidth + 8f)));
                var groups = view.Tables[player];
                for (var g = 0; g < groups.Count; g++)
                {
                    var chip = GroupChip(panel.transform, groups[g], view.Tax(player, groups[g].System));
                    Ui.Place(chip, 16f + g % perRow * (ChipWidth + 8f), 78f + g / perRow * (ChipHeight + 8f), ChipWidth, ChipHeight);
                }
            }
        }

        /// <summary>A Planet Group at a glance: its Star System's colour and name, Planets against the system's size, Tax and add-ons.</summary>
        private RectTransform GroupChip(Transform parent, PlanetGroup group, int tax)
        {
            var system = StarSystems.Get(group.System);
            var chip = Ui.Panel(system.Name, parent, CardPalette.SurfaceRaised, roundedSprite);
            if (group.IsComplete) Highlight(chip.gameObject, 2f);

            var stripe = Ui.Panel("Stripe", chip.transform, CardPalette.SystemColour(group.System));
            Ui.Place(stripe.rectTransform, 0f, 0f, 8f, ChipHeight);

            var name = Ui.Text("System", chip.transform, boldFont, 16f, CardPalette.Text, TextAlignmentOptions.Left, system.Name);
            name.fontStyle = FontStyles.UpperCase;
            Ui.Place(name.rectTransform, 14f, 4f, ChipWidth - 18f, 22f);

            var addOns = (group.SpaceStation != null ? " +S" : "") + (group.OrbitalColony != null ? " +C" : "");
            var colour = group.IsComplete ? CardPalette.Accent : CardPalette.Text;
            var detail = Ui.Text("Detail", chip.transform, bodyFont, 17f, colour, TextAlignmentOptions.Left,
                $"{group.Cards.Count}/{system.Size}  Tax {Prompts.Crystals(tax)}{addOns}");
            Ui.Place(detail.rectTransform, 14f, 28f, ChipWidth - 18f, 22f);
            return chip.rectTransform;
        }

        /// <summary>The viewer's Planet Groups side by side: a chip above the Planets and add-ons, stacked.</summary>
        private void ShowTable(RectTransform area, string title, PlayerView view, PlayerId owner)
        {
            Ui.Clear(area);
            AreaLabel(area, title.ToUpperInvariant());

            var groups = view.Tables[owner];
            var cardWidth = CardWidth * TableCardScale;
            var cardHeight = CardHeight * TableCardScale;
            var columnWidth = ChipWidth + Gap;
            for (var g = 0; g < groups.Count; g++)
            {
                var group = groups[g];
                var x = g * columnWidth;
                Ui.Place(GroupChip(area, group, view.Tax(owner, group.System)), x, 32f, ChipWidth, ChipHeight);

                var cards = group.Cards.Concat(new[] { group.SpaceStation, group.OrbitalColony }.Where(c => c != null)).ToList();
                var room = area.rect.height - 32f - ChipHeight - 8f - cardHeight;
                var step = cards.Count > 1 ? Mathf.Min(44f, room / (cards.Count - 1)) : 0f;
                for (var c = 0; c < cards.Count; c++)
                    AddCard(area, cards[c], x + (ChipWidth - cardWidth) / 2f, 32f + ChipHeight + 8f + c * step, TableCardScale);
            }
        }

        private void ShowVault(PlayerView view, PlayerId owner)
        {
            Ui.Clear(vaultArea);
            var panel = Ui.Panel("Background", vaultArea, CardPalette.Surface, roundedSprite);
            Ui.Stretch(panel.rectTransform, 0f, 28f, 0f, 0f);
            AreaLabel(vaultArea, $"VAULT  {Prompts.Crystals(view.VaultValue(owner))}");

            var cards = view.Vaults[owner];
            var cardWidth = CardWidth * TableCardScale;
            var room = vaultArea.rect.width - 32f - cardWidth;
            var step = cards.Count > 1 ? Mathf.Min(cardWidth + 8f, room / (cards.Count - 1)) : 0f;
            for (var c = 0; c < cards.Count; c++)
                AddCard(vaultArea, cards[c], 16f + c * step, 44f, TableCardScale);
        }

        /// <summary>The viewer's hand, centred and overlapping when it is wide; cards without a legal play are dimmed.</summary>
        private void ShowHand(ScreenModel screen, PlayerView view)
        {
            Ui.Clear(handArea);
            AreaLabel(handArea, $"{screen.NameOf(screen.Viewer).ToUpperInvariant()}'S HAND  {view.Hand.Count}");

            var hand = view.Hand;
            var width = handArea.rect.width;
            var step = hand.Count > 1 ? Mathf.Min(CardWidth + Gap, (width - CardWidth) / (hand.Count - 1)) : 0f;
            var start = (width - (step * (hand.Count - 1) + CardWidth)) / 2f;
            var selectable = new HashSet<int>(screen.SelectableCards);
            for (var i = 0; i < hand.Count; i++)
            {
                var card = AddCard(handArea, hand[i], start + i * step, 36f, 1f);
                if (!selectable.Contains(hand[i].InstanceId)) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
            }
        }

        private CardView AddCard(RectTransform parent, Card card, float x, float y, float scale)
        {
            var view = Instantiate(cardPrefab, parent, false);
            view.name = card.ToString();
            var rect = (RectTransform)view.transform;
            Ui.Place(rect, x, y, CardWidth, CardHeight);
            rect.localScale = new Vector3(scale, scale, 1f);
            view.Show(card.Definition, library != null ? library.Find(card.Definition.Id) : null);
            return view;
        }

        private void AreaLabel(RectTransform area, string text)
        {
            var label = Ui.Text("Label", area, boldFont, 20f, CardPalette.TextMuted, TextAlignmentOptions.Left, text);
            label.characterSpacing = 6f;
            Ui.Place(label.rectTransform, 4f, 0f, area.rect.width - 8f, 26f);
        }

        private static void Highlight(GameObject target, float width)
        {
            var outline = target.AddComponent<Outline>();
            outline.effectColor = CardPalette.Accent;
            outline.effectDistance = new Vector2(width, -width);
        }
    }
}
