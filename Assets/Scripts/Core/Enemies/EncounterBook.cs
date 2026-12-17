using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Combat;

namespace TTA.Enemies
{
    /// <summary>
    /// Fights built from the Enemies tab's "encounter" column. That column is prose for now, so the
    /// groups are typed in here by hand; bosses bring their own helpers (chains, drones, escorts) via passives.
    /// </summary>
    public static class EncounterBook
    {
        public sealed class Group
        {
            public string Name, Era, Tier;
            public List<(string Enemy, int Min, int Max)> Members = new List<(string, int, int)>();
        }

        public static readonly List<Group> All = new List<Group>
        {
            // Elemental Age, normals (early = native, late = hollowed)
            G("Witch Coven", "Elemental Age", "normal", ("Hedge Witch", 2, 3)),
            G("Stormhound Pack", "Elemental Age", "normal", ("Stormhound", 3, 3)),
            G("Stormhound Alpha", "Elemental Age", "normal", ("Stormhound Alpha", 1, 1)),
            G("Alpha + Stormhound (late)", "Elemental Age", "normal", ("Stormhound Alpha", 1, 1), ("Stormhound", 1, 1)),
            G("Zealot + Hedge Witch", "Elemental Age", "normal", ("Watchfire Zealot", 1, 1), ("Hedge Witch", 1, 1)),
            G("Two Zealots", "Elemental Age", "normal", ("Watchfire Zealot", 2, 2)),
            G("Wrecker + Stormhound", "Elemental Age", "normal", ("Saltmere Wrecker", 1, 1), ("Stormhound", 1, 1)),
            G("Two Wreckers", "Elemental Age", "normal", ("Saltmere Wrecker", 2, 2)),
            G("Delver + Hedge Witch", "Elemental Age", "normal", ("Barrow Delver", 1, 1), ("Hedge Witch", 1, 1)),
            G("Acolyte Circle", "Elemental Age", "normal", ("Ashen Acolyte", 2, 2), ("Hollow Brine", 1, 1)),
            G("Brine Tide", "Elemental Age", "normal", ("Hollow Brine", 2, 2)),
            G("Hollow Pack", "Elemental Age", "normal", ("Inkbound Hound", 3, 3)),
            G("Inkwitch + Acolyte", "Elemental Age", "normal", ("Inkwitch", 1, 1), ("Ashen Acolyte", 1, 1)),
            // Elemental Age, elites
            G("Rune-warden", "Elemental Age", "elite", ("Rune-warden", 1, 1)),
            G("Choir Precentor", "Elemental Age", "elite", ("Choir Precentor", 1, 1), ("Ashen Acolyte", 1, 1)),
            G("Bell Wraith", "Elemental Age", "elite", ("Bell Wraith", 1, 1)),
            // Bosses (any hero can meet any era's bosses)
            G("The Ashen Choir", "Elemental Age", "boss", ("The Ashen Choir", 1, 1)),
            G("The Drowned Titan", "Elemental Age", "boss", ("The Drowned Titan", 1, 1)),
            G("The Static", "Neon Sprawl", "boss", ("The Static", 1, 1)),
            G("Sable", "Neon Sprawl", "boss", ("Sable", 1, 1)),
            G("The Thousand-Eyed Warden", "Mythic Heavens", "boss", ("The Thousand-Eyed Warden", 1, 1)),
            G("The Chained Titan", "Mythic Heavens", "boss", ("The Chained Titan", 1, 1)),
            G("Dreadnought Mother", "Exo Frontier", "boss", ("Dreadnought Mother", 1, 1)),
            G("Admiral Vey Kessick", "Exo Frontier", "boss", ("Admiral Vey Kessick", 1, 1)),
        };

        static Group G(string name, string era, string tier, params (string, int, int)[] members) =>
            new Group { Name = name, Era = era, Tier = tier, Members = members.ToList() };

        public static Group Find(string name) => All.FirstOrDefault(g => g.Name == name);

        /// <summary>Spawns the group into the fight. Returns names the roster's library is missing.</summary>
        public static List<string> Spawn(CombatState s, Group g)
        {
            var missing = new List<string>();
            foreach (var (enemy, min, max) in g.Members)
            {
                if (!s.Roster.Library.TryGetValue(enemy, out var def)) { missing.Add(enemy); continue; }
                int n = max > min ? s.CombatRng.Range(min, max + 1) : min;
                for (int i = 0; i < n; i++) s.Roster.Spawn(s, def);
            }
            return missing;
        }
    }
}
