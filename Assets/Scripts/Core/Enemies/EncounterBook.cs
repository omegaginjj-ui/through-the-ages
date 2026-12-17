using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Combat;

namespace TTA.Enemies
{
    /// <summary>
    /// Fights built from the Enemies tab's encounter_ids column (FromSheet). The hand-typed list below is the
    /// fallback for an import without that column. Bosses bring their own helpers (chains, drones, escorts).
    /// </summary>
    public static class EncounterBook
    {
        public sealed class Group
        {
            public string Name, Era, Tier;
            /// <summary>"late:" in the sheet: late floors only.</summary>
            public bool LateOnly;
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

        /// <summary>
        /// Reads every row's encounter_ids: "ea.hedge_witch x2-3", "ea.zealot; ea.hedge_witch / ea.zealot x2",
        /// "late: ea.alpha; ea.stormhound". Duplicate groups listed on several rows appear once.
        /// Returns an empty list if no row has the column filled.
        /// </summary>
        public static List<Group> FromSheet(IEnumerable<EnemyDefinition> defs, List<string> warnings = null)
        {
            var list = defs.Where(d => d != null).ToList();
            var byId = list.GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First());
            var groups = new List<Group>();
            var seen = new HashSet<string>();
            int Rank(string tier) => tier == "boss" ? 2 : tier == "elite" ? 1 : 0;
            foreach (var d in list)
                foreach (var raw in (d.EncounterIds ?? "").Split(new[] { " / " }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var opt = raw.Trim();
                    bool late = opt.StartsWith("late:", StringComparison.OrdinalIgnoreCase);
                    if (late) opt = opt.Substring(5).Trim();
                    var g = new Group { LateOnly = late, Era = d.Era, Tier = "normal" };
                    var names = new List<string>();
                    foreach (var m in opt.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = m.Trim().Split(' ');
                        var id = parts[0];
                        int min = 1, max = 1;
                        if (parts.Length > 1 && parts[1].StartsWith("x"))
                        {
                            var nums = parts[1].Substring(1).Split('-');
                            int.TryParse(nums[0], out min);
                            max = nums.Length > 1 && int.TryParse(nums[1], out var hi) ? hi : min;
                        }
                        if (!byId.TryGetValue(id, out var md)) { warnings?.Add($"{d.Id}: encounter_ids names unknown enemy '{id}'"); continue; }
                        g.Members.Add((id, min, max));
                        if (Rank(md.Tier) > Rank(g.Tier)) g.Tier = md.Tier;
                        names.Add(max > 1 ? $"{md.DisplayName} x{(max > min ? $"{min}-{max}" : $"{min}")}" : md.DisplayName);
                    }
                    if (g.Members.Count == 0) continue;
                    g.Name = (late ? "(late) " : "") + string.Join(" + ", names);
                    if (seen.Add(g.Name)) groups.Add(g);
                }
            return groups.OrderBy(g => g.Era).ThenBy(g => Rank(g.Tier)).ToList();
        }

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
