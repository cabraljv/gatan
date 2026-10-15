#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Camitan.Game.Board;
using Camitan.Game.Rules;

namespace Camitan.Presentation.UI
{
    /// <summary>
    /// Per-resource discard steppers. A step is only offered while the selection can still grow into a legal
    /// <see cref="DiscardResourcesCommand"/>, and confirming returns the exact legal command.
    /// </summary>
    public sealed class HudDiscardSelection
    {
        private readonly IReadOnlyList<DiscardResourcesCommand> _legal;
        private readonly Dictionary<ResourceType, int> _selected = new Dictionary<ResourceType, int>();

        public HudDiscardSelection(IReadOnlyList<DiscardResourcesCommand> legal)
        {
            _legal = legal ?? throw new ArgumentNullException(nameof(legal));
            Required = legal.Count == 0 ? 0 : legal[0].Resources.Values.Sum();
        }

        public int Required { get; }
        public int SelectedTotal => _selected.Values.Sum();
        public int Selected(ResourceType resource) => _selected.TryGetValue(resource, out var amount) ? amount : 0;

        public bool CanIncrement(ResourceType resource) => _legal.Any(command => Covers(command, resource, 1));
        public bool CanDecrement(ResourceType resource) => Selected(resource) > 0;

        public bool Increment(ResourceType resource)
        {
            if (!CanIncrement(resource)) return false;
            _selected[resource] = Selected(resource) + 1;
            return true;
        }

        public bool Decrement(ResourceType resource)
        {
            if (!CanDecrement(resource)) return false;
            _selected[resource] = Selected(resource) - 1;
            return true;
        }

        /// <summary>The legal command equal to the current selection, or null while it matches none.</summary>
        public DiscardResourcesCommand? MatchingCommand =>
            _legal.FirstOrDefault(command => HudResources.All.All(resource => Amount(command, resource) == Selected(resource)));

        /// <summary>True when the legal list is the same discard decision this selection was built for.</summary>
        public bool IsFor(IReadOnlyList<DiscardResourcesCommand> legal) =>
            legal.Count == _legal.Count && legal.Count > 0 && legal[0].PlayerId == _legal[0].PlayerId && legal.All(_legal.Contains);

        private bool Covers(DiscardResourcesCommand command, ResourceType extra, int amount) =>
            HudResources.All.All(resource => Amount(command, resource) >= Selected(resource) + (resource == extra ? amount : 0));

        private static int Amount(DiscardResourcesCommand command, ResourceType resource) =>
            command.Resources.TryGetValue(resource, out var amount) ? amount : 0;
    }

    /// <summary>
    /// Domestic offer builder (one resource type for another). The offer can only be proposed when it is exactly one of
    /// the session's legal <see cref="ProposeDomesticTradeCommand"/>s.
    /// </summary>
    public sealed class HudDomesticOffer
    {
        private IReadOnlyList<ProposeDomesticTradeCommand> _legal;

        public HudDomesticOffer(IReadOnlyList<ProposeDomesticTradeCommand> legal)
        {
            _legal = legal ?? throw new ArgumentNullException(nameof(legal));
            Normalize();
        }

        public PlayerId? Target { get; private set; }
        public ResourceType? Offered { get; private set; }
        public int OfferedAmount { get; private set; }
        public ResourceType? Requested { get; private set; }
        public int RequestedAmount { get; private set; }

        /// <summary>Rivals that can receive at least one legal offer, in first-seen order.</summary>
        public IReadOnlyList<PlayerId> Targets => _legal.Select(command => command.Target).Distinct().ToArray();

        public bool CanOffer(ResourceType resource) => Target.HasValue && _legal.Any(command => command.Target == Target && command.OfferedResource == resource);

        public bool CanRequest(ResourceType resource) => Target.HasValue && Offered.HasValue &&
            _legal.Any(command => command.Target == Target && command.OfferedResource == Offered && command.RequestedResource == resource);

        public int MaxOfferedAmount => Target.HasValue && Offered.HasValue
            ? _legal.Where(command => command.Target == Target && command.OfferedResource == Offered).Select(command => command.OfferedAmount).DefaultIfEmpty(0).Max()
            : 0;

        public int MaxRequestedAmount => Target.HasValue && Offered.HasValue && Requested.HasValue
            ? _legal.Where(command => command.Target == Target && command.OfferedResource == Offered && command.RequestedResource == Requested)
                .Select(command => command.RequestedAmount).DefaultIfEmpty(0).Max()
            : 0;

        public ProposeDomesticTradeCommand? MatchingCommand => _legal.FirstOrDefault(command =>
            command.Target == Target && command.OfferedResource == Offered && command.OfferedAmount == OfferedAmount &&
            command.RequestedResource == Requested && command.RequestedAmount == RequestedAmount);

        /// <summary>Re-targets the builder at a new legal list, keeping as much of the current offer as is still legal.</summary>
        public void Update(IReadOnlyList<ProposeDomesticTradeCommand> legal)
        {
            _legal = legal ?? throw new ArgumentNullException(nameof(legal));
            Normalize();
        }

        public void SelectTarget(PlayerId target) { Target = target; Normalize(); }
        public void SelectOffered(ResourceType resource) { Offered = resource; Normalize(); }
        public void SelectRequested(ResourceType resource) { Requested = resource; Normalize(); }
        public void ChangeOfferedAmount(int delta) { OfferedAmount += delta; Normalize(); }
        public void ChangeRequestedAmount(int delta) { RequestedAmount += delta; Normalize(); }

        private void Normalize()
        {
            var targets = Targets;
            if (!Target.HasValue || !targets.Contains(Target.Value)) Target = targets.Count > 0 ? targets[0] : (PlayerId?)null;
            if (!Offered.HasValue || !CanOffer(Offered.Value)) Offered = HudResources.All.Where(CanOffer).Select(r => (ResourceType?)r).FirstOrDefault();
            if (!Requested.HasValue || !CanRequest(Requested.Value)) Requested = HudResources.All.Where(CanRequest).Select(r => (ResourceType?)r).FirstOrDefault();
            OfferedAmount = Clamp(OfferedAmount, MaxOfferedAmount);
            RequestedAmount = Clamp(RequestedAmount, MaxRequestedAmount);
        }

        private static int Clamp(int value, int max) => max <= 0 ? 0 : Math.Max(1, Math.Min(max, value));
    }

    /// <summary>Bountiful year picker: two resource slots that may repeat; confirms only a legal pair.</summary>
    public sealed class HudResourcePair
    {
        private readonly IReadOnlyList<PlayYearOfPlentyCommand> _legal;
        private readonly List<ResourceType> _picked = new List<ResourceType>();

        public HudResourcePair(IReadOnlyList<PlayYearOfPlentyCommand> legal) => _legal = legal ?? throw new ArgumentNullException(nameof(legal));

        public IReadOnlyList<ResourceType> Picked => _picked;

        public bool CanPick(ResourceType resource)
        {
            if (_picked.Count >= 2) return false;
            if (_picked.Count == 0) return _legal.Any(command => command.First == resource || command.Second == resource);
            return Find(_picked[0], resource) != null;
        }

        public bool Pick(ResourceType resource)
        {
            if (!CanPick(resource)) return false;
            _picked.Add(resource);
            return true;
        }

        public void RemoveAt(int index)
        {
            if (index >= 0 && index < _picked.Count) _picked.RemoveAt(index);
        }

        public PlayYearOfPlentyCommand? MatchingCommand => _picked.Count == 2 ? Find(_picked[0], _picked[1]) : null;

        private PlayYearOfPlentyCommand? Find(ResourceType first, ResourceType second) => _legal.FirstOrDefault(command =>
            command.First == first && command.Second == second || command.First == second && command.Second == first);
    }

    /// <summary>Resource display order shared by the HUD.</summary>
    public static class HudResources
    {
        public static readonly ResourceType[] All = (ResourceType[])Enum.GetValues(typeof(ResourceType));
    }
}
