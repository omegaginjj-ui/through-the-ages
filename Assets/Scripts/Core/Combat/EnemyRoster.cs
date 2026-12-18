using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Enemies;

namespace TTA.Combat
{
    /// <summary>
    /// Builds sheet enemies into a fight (HP roll, act scaling, move lists) and runs their hand-coded passives.
    /// Act scaling (How to use row 66): HP x1/1.4/1.8, damage x0.7/0.9/1.1 for acts 1/2/3 (Balance report 6), rounded down.
    /// </summary>
    public sealed class EnemyRoster
    {
        public int Act = 1;
        public readonly Dictionary<string, EnemyDefinition> Library = new Dictionary<string, EnemyDefinition>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<Combatant, EnemyDefinition> DefOf = new Dictionary<Combatant, EnemyDefinition>();
        public readonly Dictionary<Combatant, string> Names = new Dictionary<Combatant, string>();
        /// <summary>Boss parts and helpers (chains, drones, escorts): the fight ends when everything else is dead.</summary>
        public readonly HashSet<Combatant> Minions = new HashSet<Combatant>();
        public readonly HashSet<Combatant> ActsFirst = new HashSet<Combatant>();
        public readonly Dictionary<Combatant, int> PendingRevive = new Dictionary<Combatant, int>();
        public int EnemyTurns;
        public int Verses;
        /// <summary>Cards played this turn by type (The Thousand-Eyed Warden's Foresight).</summary>
        public readonly Dictionary<CardType, int> TypeCounts = new Dictionary<CardType, int>();
        public readonly List<string> Warnings = new List<string>();

        private readonly List<Action<CombatState>> turnStart = new List<Action<CombatState>>();
        private readonly List<Action<CombatState>> turnEnd = new List<Action<CombatState>>();
        private readonly List<Func<CombatState, CardInstance, bool>> counters = new List<Func<CombatState, CardInstance, bool>>();
        private int spawned;

        public float HpMult => Act >= 3 ? 1.8f : Act == 2 ? 1.4f : 1f;
        public float DamageMult => Act >= 3 ? 1.1f : Act == 2 ? 0.9f : 0.7f;
        public int ScaleDamage(int n) => (int)Math.Floor(n * DamageMult);
        public int ScaleHp(int n) => (int)Math.Floor(n * HpMult);

        public string NameOf(Combatant c) => Names.TryGetValue(c, out var n) ? n : c.Id;

        public void AddToLibrary(IEnumerable<EnemyDefinition> defs)
        {
            // Re-parse from the sheet text: Unity's serializer can't keep a null Phase2Move, and this keeps
            // fights in step with the parser even if the assets were imported by an older version.
            foreach (var d in defs.Where(d => d != null)) { d.ParseFromText(); Library[d.Id] = d; Library[d.DisplayName] = d; }
        }

        /// <summary>Adds the enemy (or, for multi-part bosses, all its parts) to the fight.</summary>
        public Combatant Spawn(CombatState s, EnemyDefinition def, bool minion = false)
        {
            if (def.Id == "ea.ashen_choir") return BuildChoir(s, def);
            int hp = def.HpMax > def.HpMin ? s.CombatRng.Range(def.HpMin, def.HpMax + 1) : def.HpMin;
            var e = Add(s, def.DisplayName, ScaleHp(Math.Max(1, hp)), minion);
            DefOf[e] = def;
            var brain = new EnemyBrain(def.Intents, def.Loop) { RandomStart = def.RandomStart, Phase2Move = def.Phase2Move != null && def.Phase2Move.UsesSteps ? def.Phase2Move : null, Phase2Adds = def.Phase2Adds.ToList() };
            s.SetBrain(e, brain);
            if (brain.Phase2Move != null || brain.Phase2Adds.Count > 0)
                // Phase 2 starts the moment it drops to half: its shown intent changes to the phase move right away.
                s.Hooks.DamageDealt += (st, src, dst, lost) =>
                {
                    if (dst != e || e.IsDead || brain.Phase2Done || e.Hp * 2 > e.MaxHp) return;
                    brain.EnterPhase2();
                    st.Log(new CombatEvent(CombatEventKind.Status, e.Id, e.Id, 2, "Phase 2"));
                };
            AttachPassives(s, e, def);
            return e;
        }

        public Combatant Summon(CombatState s, string name)
        {
            if (Library.TryGetValue(name, out var def)) return Spawn(s, def);
            if (BuiltIn.TryGetValue(name, out var spec))
            {
                if (MaxAlive.TryGetValue(name, out int max) && s.LivingEnemies.Count(x => NameOf(x) == name) >= max) return null;
                var e = Add(s, name, ScaleHp(spec.hp), true);
                s.SetBrain(e, new EnemyBrain(spec.moves()));
                return e;
            }
            Warnings.Add($"Summon: no enemy called {name}");
            return null;
        }

        private Combatant Add(CombatState s, string name, int hp, bool minion)
        {
            int same = Names.Values.Count(n => n == name);
            var e = new Combatant(same > 0 ? $"{name} {same + 1}" : name, hp);
            Names[e] = name;
            s.Enemies.Add(e);
            if (minion) Minions.Add(e);
            spawned++;
            return e;
        }

        // ---------- hooks called by CombatState ----------

        internal void OnEnemyTurnStart(CombatState s)
        {
            foreach (var kv in PendingRevive.ToList())
            {
                kv.Key.Revive(kv.Value);
                s.Log(new CombatEvent(CombatEventKind.Status, kv.Key.Id, kv.Key.Id, kv.Value, "Resurface"));
            }
            PendingRevive.Clear();
            foreach (var f in turnStart) f(s);
        }

        internal void OnEnemyTurnEnd(CombatState s)
        {
            EnemyTurns++;
            foreach (var f in turnEnd) f(s);
            // Telegraph N: warn while the move is 1..N turns beyond the shown intent (value = turns until it lands).
            foreach (var e in s.LivingEnemies)
                if (s.Brains.TryGetValue(e, out var b))
                    for (int k = 1; k <= 2; k++)
                        if (b.Peek(k) is Intent i && i.Telegraph >= k)
                            s.Log(new CombatEvent(CombatEventKind.Telegraph, e.Id, s.Player.Id, k, i.Name));
        }

        internal void OnPlayerTurnStart(CombatState s) => TypeCounts.Clear();

        /// <summary>True if an enemy passive cancels this card (it is paid for and discarded, but does nothing).</summary>
        internal bool Counters(CombatState s, CardInstance card)
        {
            TypeCounts.TryGetValue(card.Definition.Type, out int n);
            TypeCounts[card.Definition.Type] = n + 1;
            return counters.Any(f => f(s, card));
        }

        public IEnumerable<Combatant> OrderForTurn(CombatState s) =>
            s.LivingEnemies.OrderBy(e => ActsFirst.Contains(e) ? 0 : 1).ToList();

        // ---------- passives (hand-coded, Enemies tab "passives" column) ----------

        private void AttachPassives(CombatState s, Combatant e, EnemyDefinition def)
        {
            var text = def.Passives ?? "";
            if (text.StartsWith("Pack")) ActsFirst.Add(e);
            switch (def.Id)
            {
                case "ea.barrow_delver": e.GainBlock(6); break;                                    // Stoneskin
                case "ea.hollow_brine":                                                             // Resurface
                {
                    bool used = false;
                    s.Hooks.EnemyDied += (st, dead) => { if (dead == e && !used) { used = true; PendingRevive[e] = 12; } };
                    break;
                }
                case "ea.rune_warden":                                                              // Rebuke
                    s.Hooks.DamageDealt += (st, src, dst, lost) =>
                    {
                        if (dst != e || src != st.Player || lost < 12 || e.IsDead) return;
                        e.GainBlock(6);
                        st.Queue.EnqueueFront(new DamageAction(e, st.Player, 4) { IsReaction = true });
                    };
                    break;
                case "ea.choir_precentor":                                                          // Conductor
                {
                    double cut = Percent(text, 25);
                    s.Modifiers.Damage.Add((src, dst, amount) =>
                        dst == e && s.LivingEnemies.Any(x => NameOf(x) == "Ashen Acolyte") ? (int)Math.Floor(amount * (1 - cut)) : amount);
                    break;
                }
                case "ea.bell_wraith":                                                              // Echo
                    s.Hooks.CardPlayed += (st, card) => { if (!e.IsDead && st.CardsPlayedThisTurn % 3 == 0) e.GainBlock(5); };
                    break;
                case "ea.drowned_titan":                                                            // Rising Tide
                    turnEnd.Add(st =>
                    {
                        if (e.IsDead || EnemyTurns % 3 != 0) return;
                        e.AddStatus("Strength", 1);
                        st.Deck.DrawPile.Insert(st.CombatRng.Range(0, st.Deck.DrawPile.Count + 1), StatusCards.Make("Brine"));
                    });
                    break;
                case "ns.the_static":                                                               // Erase feeds Strength
                {
                    int paid = 0;
                    turnEnd.Add(st => { int due = st.Deck.Erased.Count / 4; if (due > paid && !e.IsDead) { e.AddStatus("Strength", due - paid); paid = due; } });
                    break;
                }
                case "ns.sable":                                                                    // Countermeasures; daemons at half HP
                {
                    s.Hooks.CardPlayed += (st, card) => { if (!e.IsDead && card.Definition.Type == CardType.Power) { e.GainBlock(6); e.AddStatus("Strength", 1); } };
                    bool called = false;
                    turnStart.Add(st => { if (!called && !e.IsDead && e.Hp * 2 <= e.MaxHp) { called = true; Summon(st, "ICE Daemon"); Summon(st, "ICE Daemon"); } });
                    break;
                }
                case "mh.thousand_eyed_warden":                                                     // Foresight
                    counters.Add((st, card) =>
                    {
                        if (e.IsDead || TypeCounts[card.Definition.Type] != 3) return false;
                        e.GainBlock(5);
                        st.Log(new CombatEvent(CombatEventKind.Status, e.Id, st.Player.Id, 0, "Countered " + card.Definition.DisplayName));
                        return true;
                    });
                    break;
                case "mh.chained_titan":                                                            // Bound
                {
                    var chains = Enumerable.Range(0, 4).Select(i => Summon(s, "Chain")).Where(c => c != null).ToList();
                    s.Modifiers.Damage.Add((src, dst, amount) => src == e ? (int)Math.Floor(amount * Math.Max(0, 1 - 0.2 * chains.Count(c => !c.IsDead))) : amount);
                    turnEnd.Add(st =>
                    {
                        if (EnemyTurns % 3 != 0) return;
                        var chain = chains.FirstOrDefault(c => !c.IsDead);
                        if (chain != null) chain.LoseHp(chain.Hp);
                    });
                    break;
                }
                case "ef.dreadnought_mother":                                                       // Armour Plates; starts with 2 Drones
                {
                    // "20 plating ... shown as 3 plates (break at 13, 7 and 0)": one pool that never fades; Repair Swarm doesn't restore it.
                    var pm = System.Text.RegularExpressions.Regex.Match(text, @"(\d+) plating");
                    int plating = pm.Success ? int.Parse(pm.Groups[1].Value) : 20;
                    var bm = System.Text.RegularExpressions.Regex.Match(text, @"break at ([\d ,and]+)");
                    if (bm.Success) PlateBreaks = System.Text.RegularExpressions.Regex.Matches(bm.Groups[1].Value, @"\d+").Cast<System.Text.RegularExpressions.Match>().Select(x => int.Parse(x.Value)).ToArray();
                    var mm = System.Text.RegularExpressions.Regex.Match(text, @"max (\d+)");
                    if (mm.Success) MaxAlive["Drone"] = int.Parse(mm.Groups[1].Value);
                    e.AddStatus("Plating", plating);
                    s.Modifiers.Damage.Add((src, dst, amount) =>
                    {
                        if (dst != e || src != s.Player) return amount;
                        int p = e.GetStatus("Plating"), absorbed = Math.Min(p, amount);
                        if (absorbed <= 0) return amount;
                        e.AddStatus("Plating", -absorbed);
                        int before = PlatesLeft(p), after = PlatesLeft(p - absorbed);
                        for (int k = before; k > after; k--) s.Log(new CombatEvent(CombatEventKind.Status, e.Id, e.Id, k - 1, "Plate breaks"));
                        return amount - absorbed;
                    });
                    Summon(s, "Drone"); Summon(s, "Drone");                           // "+ 2 Drones" at the start
                    break;
                }
                case "ef.admiral_kessick":                                                          // Command; starts with an Escort
                {
                    Summon(s, "Escort");
                    double cut = Percent(text, 20);
                    s.Modifiers.Damage.Add((src, dst, amount) => dst == e && s.LivingEnemies.Any(x => NameOf(x) == "Escort") ? (int)Math.Floor(amount * (1 - cut)) : amount);
                    break;
                }
                default:
                    if (text.Length > 0 && !text.StartsWith("Pack")) Warnings.Add($"{def.Id}: passive not built yet: {text}");
                    break;
            }
        }

        /// <summary>Plating values where a plate breaks (sheet: "break at 13, 7 and 0").</summary>
        public static int[] PlateBreaks = { 13, 7, 0 };
        /// <summary>Dreadnought plates still standing for a plating pool (20 = 3, 14 = 3, 13 = 2, 7 = 1, 0 = 0).</summary>
        public static int PlatesLeft(int plating) => PlateBreaks.Count(b => plating > b);

        /// <summary>First "N%" in the passive text as a fraction, so Balance can retune it on the sheet.</summary>
        static double Percent(string text, int fallback)
        {
            var m = System.Text.RegularExpressions.Regex.Match(text ?? "", @"(\d+)%");
            return (m.Success ? int.Parse(m.Groups[1].Value) : fallback) / 100.0;
        }

        static int NumberAfter(string text, string phrase, int fallback)
        {
            var m = System.Text.RegularExpressions.Regex.Match(text ?? "", System.Text.RegularExpressions.Regex.Escape(phrase) + @"\s*(\d+)");
            return m.Success ? int.Parse(m.Groups[1].Value) : fallback;
        }

        /// <summary>The Ashen Choir: three 50 HP voices with their own two-move cycles and a shared Verse count.</summary>
        private Combatant BuildChoir(CombatState s, EnemyDefinition def)
        {
            var voices = new List<Combatant>();
            Intent crescendo = null;
            int threshold = NumberAfter(def.IntentsText, "when Verses reach", 8);
            foreach (var raw in (def.IntentsText ?? "").Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries))
            {
                var part = raw.Trim();
                int colon = part.IndexOf(':');
                var name = part.Substring(0, colon).Trim();
                var body = part.Substring(colon + 1).Trim();
                if (name.StartsWith("Crescendo"))
                {
                    body = body.Split(';')[0];
                    crescendo = EnemyDefinition.ParseIntent("Crescendo: " + body, Warnings);
                    crescendo.Steps.Add(new EnemyHook { Run = (st, self) => { Verses = 0; st.Log(new CombatEvent(CombatEventKind.Status, self.Id, self.Id, 0, "Verses reset")); } });
                    continue;
                }
                var moves = body.Split('/').Select((m, i) => EnemyDefinition.ParseIntent($"{name} {i + 1}: {m.Trim()}", Warnings)).ToList();
                var v = Add(s, name, ScaleHp(def.HpMin > 0 ? def.HpMin : 50), false);
                DefOf[v] = def;
                s.SetBrain(v, new EnemyBrain(moves));
                voices.Add(v);
            }
            // Falter: when a voice falls, each other living voice skips its next move (its cycle doesn't advance).
            if ((def.Passives ?? "").Contains("Falter"))
                s.Hooks.EnemyDied += (st, dead) =>
                {
                    if (!voices.Contains(dead)) return;
                    foreach (var v in voices.Where(v => v != dead && !v.IsDead))
                    {
                        st.Brains[v].Override(new Intent { Kind = IntentKind.Steps, Name = "Falter" });
                        st.Log(new CombatEvent(CombatEventKind.Status, v.Id, v.Id, 0, "Falters"));
                    }
                };
            // Discord: a big single hit on a voice knocks the Choir back 2 Verses.
            if ((def.Passives ?? "").Contains("Discord"))
            {
                int big = NumberAfter(def.Passives, "one hit deals", 12), loss = NumberAfter(def.Passives, "the Choir loses", 2);
                s.Hooks.DamageDealt += (st, src, dst, lost) =>
                {
                    if (src != st.Player || !voices.Contains(dst) || lost < big) return;
                    Verses = Math.Max(0, Verses - loss);
                    st.Log(new CombatEvent(CombatEventKind.Status, dst.Id, dst.Id, Verses, "Discord (Verses)"));
                };
            }
            bool lastBuffed = false;
            turnEnd.Add(st =>
            {
                var living = voices.Where(v => !v.IsDead).ToList();
                if (living.Count == 0) return;
                Verses += living.Count;                                       // One Voice
                if (living.Count == 1 && !lastBuffed) { lastBuffed = true; living[0].AddStatus("Strength", 3); }
                // Queued, not fired: Verses reset only when it lands (Elowen 22:24 UTC). Falter delays it but can't cancel it.
                if (Verses >= threshold && crescendo != null && !living.Any(v => st.Brains[v].HasPending(crescendo)))
                    st.Brains[living[0]].Override(crescendo);
            });
            return voices.FirstOrDefault();
        }

        static readonly Dictionary<string, int> MaxAlive = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["Drone"] = 3 };

        // Helpers the sheet names but doesn't list as rows.
        private static readonly Dictionary<string, (int hp, Func<List<Intent>> moves)> BuiltIn = new Dictionary<string, (int, Func<List<Intent>>)>(StringComparer.OrdinalIgnoreCase)
        {
            ["Drone"] = (12, () => new List<Intent> { EnemyDefinition.ParseIntent("Strafe: Attack 4", null) }),
            ["Escort"] = (20, () => new List<Intent> { EnemyDefinition.ParseIntent("Escort Fire: Attack 8", null), EnemyDefinition.ParseIntent("Screen: Guard 6", null) }),
            ["ICE Daemon"] = (20, () => new List<Intent> { EnemyDefinition.ParseIntent("Spike: Attack 6", null) }),
            ["Chain"] = (20, () => new List<Intent>()),
        };
    }
}
