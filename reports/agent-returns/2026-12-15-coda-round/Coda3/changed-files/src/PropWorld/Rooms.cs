using System.Collections.Immutable;
using Fronglet.Props.Catalogue;
using Fronglet.Simulation;

namespace Fronglet.PropWorld;

public sealed partial class WorldBridge
{
    private static IEnumerable<Input> Rooms(WorldSave save, WorldStamp stamp)
    {
        foreach (var b in save.Gameplay?.Buildings ?? [])
        {
            var room = Registry.Rooms.FirstOrDefault(r => r.Kind == b.Kind);
            var slots = (b.SleepingSlots ?? []).ToImmutableArray();
            string? error = b.Id == Guid.Empty ? "invalid_identity" : null;
            if (b.Kind == "town_hall" ? slots.Length != 3 : slots.Length != 0) error = "invalid_sleeping_slots";
            if (b.Stock == null || b.Stock.Any(x => x.Value < 0)) error = "invalid_stock";
            bool stock = b.Stock?.Any(x => x.Value > 0 && ItemCatalog.IsFood(x.Key)) == true;
            int mask = b.Kind == "house" && b.ResidentId != null ? 1 : 0;
            if (b.Kind == "town_hall" && slots.Length == 3)
                for (int i = 0; i < slots.Length; i++) if (slots[i] != null) mask |= 1 << i;
            yield return new(Identity(stamp, "building", b.Id), b.Kind, "room", b.X, b.Y, 60, 60,
                new(Resident: b.ResidentId, SleepingSlots: slots, FoodStock: stock),
                room == null ? null : Selection.For("building." + b.Kind, state: new(mask,
                    stock && b.Kind is ("town_hall" or "restaurant"), "none")), error);
        }
        foreach (var s in (save.Version >= 3 ? save.Settlements?.Sites : null) ?? [])
        {
            // Completed/canceled entries are history. The completed room has the same source ID.
            if (s.Status is "completed" or "canceled") continue;
            bool mapped = s.Kind is "house" or "town_hall";
            string? error = s.Id == Guid.Empty ? "invalid_identity" : null;
            if (s.Status != "active" || !float.IsFinite(s.Work) || s.Work < 0 || s.Work > s.RequiredWork ||
                s.Delivered < 0 || s.Delivered > s.Required || (s.Work > 0 && s.Delivered != s.Required))
                error = "invalid_construction_state";
            // Cosmetic discrete steps only. Exact work and timber remain in VisualState.
            string phase = s.Work > 0 ? "planks" : s.Delivered > 0 ? "frame" : "posts";
            yield return new(Identity(stamp, "building", s.Id), s.Kind, "site", s.Position.X, s.Position.Y, 60, 60,
                new(Delivered: s.Delivered, Required: s.Required, Work: s.Work, RequiredWork: s.RequiredWork),
                mapped ? Selection.For("construction.site", state: new(0, false, phase)) : null, error);
        }
    }
}
