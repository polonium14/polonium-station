using System.Numerics;
using Content.Shared._Polonium.Forensics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._Polonium.Forensics;

/// <summary>
/// The cork part of the detective's board: cards that can be dragged around, and the strings between them.
/// </summary>
public sealed class DetectiveBoardCanvas : LayoutContainer
{
    public event Action<int, Vector2>? OnMoved;
    public event Action<int>? OnPinPressed;
    public event Action<int>? OnLook;
    public event Action<int>? OnDescribe;
    public event Action<int>? OnUnpin;

    private readonly Dictionary<int, DetectiveBoardCard> _cards = [];
    private readonly StringLayer _strings;
    private DetectiveCase? _case;

    public DetectiveBoardCanvas()
    {
        MinSize = DetectiveBoardComponent.Size + DetectiveBoardCard.CardSize;
        _strings = new StringLayer(this) { MinSize = MinSize, MouseFilter = MouseFilterMode.Ignore };
        AddChild(_strings);
    }

    public void HighlightPin(int? evidence)
    {
        foreach (var (id, card) in _cards)
        {
            card.HighlightPin(id == evidence);
        }
    }

    public void UpdateCase(DetectiveCase? boardCase, Dictionary<int, DetectiveBoardContentMessage> contents)
    {
        _case = boardCase;

        var present = new HashSet<int>();
        foreach (var evidence in boardCase?.Evidence ?? [])
        {
            present.Add(evidence.Id);
            if (!_cards.TryGetValue(evidence.Id, out var card))
            {
                card = CreateCard(evidence.Id);
                if (contents.TryGetValue(evidence.Id, out var content))
                    card.UpdateContent(content);
            }

            card.UpdateEvidence(evidence);
            if (!card.Dragging)
                SetPosition(card, evidence.Position);
        }

        foreach (var (id, card) in _cards)
        {
            if (present.Contains(id))
                continue;

            _cards.Remove(id);
            card.Orphan();
        }

        _strings.SetPositionLast();
    }

    public void UpdateContent(DetectiveBoardContentMessage content)
    {
        if (_cards.TryGetValue(content.EvidenceId, out var card))
            card.UpdateContent(content);
    }

    private DetectiveBoardCard CreateCard(int id)
    {
        var card = new DetectiveBoardCard();
        card.OnDragged += delta =>
            SetPosition(card, Vector2.Clamp(card.Position + delta, Vector2.Zero, DetectiveBoardComponent.Size));
        card.OnDropped += () => OnMoved?.Invoke(id, card.Position);
        card.OnPinPressed += () => OnPinPressed?.Invoke(id);
        card.OnLook += () => OnLook?.Invoke(id);
        card.OnDescribe += () => OnDescribe?.Invoke(id);
        card.OnUnpin += () => OnUnpin?.Invoke(id);
        _cards.Add(id, card);
        AddChild(card);
        return card;
    }

    /// <summary>
    /// Drawn over the cards, but clicks go through it.
    /// </summary>
    private sealed class StringLayer(DetectiveBoardCanvas canvas) : Control
    {
        private const int Thickness = 3;
        private static readonly Color StringColor = Color.FromHex("#c01818");

        protected override void Draw(DrawingHandleScreen handle)
        {
            base.Draw(handle);

            if (canvas._case == null)
                return;

            foreach (var (first, second) in canvas._case.Strings)
            {
                if (!canvas._cards.TryGetValue(first, out var from) || !canvas._cards.TryGetValue(second, out var to))
                    continue;

                for (var i = 0; i < Thickness; i++)
                {
                    var offset = new Vector2(i, i);
                    handle.DrawLine(from.PinPosition * UIScale + offset, to.PinPosition * UIScale + offset, StringColor);
                }
            }
        }
    }
}
