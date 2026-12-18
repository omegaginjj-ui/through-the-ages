using System.Collections.Generic;
using System.Linq;
using System.Text;
using TTA.Cards;
using TTA.Combat;
using TTA.Enemies;
using TTA.Run;
using UnityEngine;

namespace TTA.Game
{
    /// <summary>
    /// Greybox combat screen for playtesting the rules (IMGUI: no art, prefabs or fonts needed).
    /// Click a card, then an enemy if it needs a target; End Turn runs the enemy turn.
    /// Built by Tools > Through the Ages > Open Lyra Combat Sandbox.
    /// </summary>
    public sealed class LyraCombatSandbox : MonoBehaviour
    {
        [Tooltip("Hero whose system to switch on: lyra, glitch, rook or theo")]
        public string Hero = "lyra";
        public int PlayerHp = 80;
        [Tooltip("Starting deck. The menu fills this from the starter column of the card sheet.")]
        public List<CardDefinition> Deck = new List<CardDefinition>();
        [Tooltip("Glitch only: her generated ultimates")]
        public List<CardDefinition> Ultimates = new List<CardDefinition>();
        public ulong Seed = 1;
        [Tooltip("Imported Enemies tab. Empty = the old placeholder Hollow enemies.")]
        public List<EnemyDefinition> EnemyLibrary = new List<EnemyDefinition>();
        [Range(1, 3)] public int Act = 1;

        private CombatState state;
        private CardInstance selected;
        private string encounter;
        private Vector2 logScroll;
        private int seen;
        private readonly List<string> log = new List<string>();
        private Vector2 pickScroll;
        private bool UseSheet => EnemyLibrary.Any(d => d != null);

        private List<EncounterBook.Group> sheetGroups;
        private List<EncounterBook.Group> Groups
        {
            get
            {
                if (sheetGroups == null)
                {
                    sheetGroups = EncounterBook.FromSheet(EnemyLibrary);
                    if (sheetGroups.Count == 0) sheetGroups = EncounterBook.All;   // imported before encounter_ids existed
                }
                return sheetGroups;
            }
        }

        private IEnumerable<string> EncounterNames => UseSheet
            ? Groups.Select(g => g.Name)
            : TestEnemies.Encounters.Keys;

        private void Start() => NewFight(EncounterNames.First());

        private void NewFight(string name)
        {
            encounter = name;
            int uid = 1;
            foreach (var d in Deck.Concat(Ultimates).Where(d => d != null && !string.IsNullOrEmpty(d.EffectsSource)))
                d.Effects = Effects.EffectParser.Parse(d.EffectsSource).Steps;      // fresh from the sheet text
            var cards = Deck.Where(d => d != null).Select(d => new CardInstance(uid++, d)).ToList();
            selected = null; log.Clear(); seen = 0;
            if (UseSheet)
            {
                state = new CombatState(new Combatant(Hero, PlayerHp), new List<Combatant>(), cards, new RunRandom(Seed));
                state.Roster.Act = Act;
                state.Roster.AddToLibrary(EnemyLibrary);
                state.SetupHero(Hero, Ultimates);
                foreach (var m in EncounterBook.Spawn(state, Groups.First(g => g.Name == name))) log.Add($"<color=#ff6666>Not imported: {m}</color>");
                foreach (var w in state.Roster.Warnings) log.Add($"<color=#ffaa55>{w}</color>");
            }
            else
            {
                var specs = TestEnemies.Encounters[name];
                var foes = specs.Select((s, i) => new Combatant(specs.Count(x => x.Id == s.Id) > 1 ? $"{s.Id} {i + 1}" : s.Id, s.Hp)).ToList();
                state = new CombatState(new Combatant(Hero, PlayerHp), foes, cards, new RunRandom(Seed));
                state.SetupHero(Hero, Ultimates);
                for (int i = 0; i < foes.Count; i++) state.SetBrain(foes[i], new EnemyBrain(specs[i].Moves, specs[i].Loop));
            }
            state.StartPlayerTurn();
            Pull();
        }

        private string IntentText(Combatant e)
        {
            var i = state.IntentOf(e);
            if (i == null) return "—";
            var text = i.UsesSteps ? i.Show(state, e) : i.ToString();
            if (state.Brains.TryGetValue(e, out var b))
                for (int k = 1; k <= 2; k++)
                    if (b.Peek(k) is Intent t && t.Telegraph >= k) text += $"\n<color=#ff4444>WARNING: {t.Name} in {k + 1} turns</color>";
            return text;
        }

        private void Pull()
        {
            for (; seen < state.Events.Count; seen++)
            {
                var e = state.Events[seen];
                if (e.Kind == CombatEventKind.Draw) continue;
                log.Add(Describe(e));
            }
            logScroll.y = float.MaxValue;
        }

        private static string Describe(CombatEvent e)
        {
            switch (e.Kind)
            {
                case CombatEventKind.CardPlayed: return $"<b>Played {e.Detail}</b>";
                case CombatEventKind.Damage: return $"  {e.Source ?? "Burn"} hits {e.Target} for {e.Amount}{(e.Detail != null ? " " + e.Detail : "")}";
                case CombatEventKind.Reaction: return $"  <color=#ffcc44>{e.Detail}!</color> on {e.Target}";
                case CombatEventKind.TurnStart: return $"<color=#88ccff>— Turn {e.Amount} —</color>";
                case CombatEventKind.Intent: return $"{e.Source}: {e.Detail}";
                case CombatEventKind.Death: return $"  <color=#ff6666>{e.Target} falls</color>";
                case CombatEventKind.Telegraph: return $"<color=#ff4444>{e.Source} is preparing {e.Detail} ({e.Amount + 1} turns)</color>";
                case CombatEventKind.Status: return $"  {e.Target}: {e.Detail} {e.Amount}";
                default: return "  " + e;
            }
        }

        private void PlayOn(Combatant target)
        {
            if (selected == null) return;
            if (!state.PlayCard(selected, target)) log.Add(StatusCards.IsUnplayable(selected) ? "That card can't be played." : "Not enough energy.");
            selected = null;
            Pull();
        }

        private void OnGUI()
        {
            if (state == null) return;
            GUI.skin.label.richText = true;
            float w = Screen.width, h = Screen.height;

            // Top bar: encounter picker (scrolls sideways), act, seed, restart.
            GUILayout.BeginArea(new Rect(10, 10, w - 20, 36));
            GUILayout.BeginHorizontal();
            if (UseSheet)
                for (int a = 1; a <= 3; a++)
                    if (GUILayout.Button(a == Act ? $"[Act {a}]" : $"Act {a}", GUILayout.Width(60))) { Act = a; NewFight(encounter); }
            GUILayout.Label($"Seed {Seed}", GUILayout.Width(70));
            if (GUILayout.Button("New seed", GUILayout.Width(80))) { Seed++; NewFight(encounter); }
            pickScroll = GUILayout.BeginScrollView(pickScroll, GUILayout.Height(36));
            GUILayout.BeginHorizontal();
            foreach (var name in EncounterNames.ToList())
                if (GUILayout.Button(name == encounter ? $"[{name}]" : name, GUILayout.ExpandWidth(false))) NewFight(name);
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // Enemies across the top.
            var enemies = state.Enemies;
            float ew = Mathf.Min(260, (w - 20) / Mathf.Max(1, enemies.Count));
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                var r = new Rect(10 + i * ew, 50, ew - 10, 170);
                if (!e.IsDead && state.Roster.Minions.Contains(e)) GUI.color = new Color(0.8f, 0.8f, 1f);
                GUI.Box(r, "");
                GUI.color = Color.white;
                GUILayout.BeginArea(new Rect(r.x + 8, r.y + 6, r.width - 16, r.height - 12));
                GUILayout.Label($"<b>{e.Id}</b>");
                GUILayout.Label(e.IsDead ? "<color=#ff6666>Defeated</color>" : $"HP {e.Hp}/{e.MaxHp}   Guard {e.Block}");
                if (!e.IsDead)
                {
                    GUILayout.Label($"Intent: <color=#ff9966>{IntentText(e)}</color>");
                    GUILayout.Label(Statuses(e));
                    bool needsTarget = selected != null && selected.Definition.Target == CardTarget.One;
                    if (needsTarget && GUILayout.Button("Target")) PlayOn(e);
                }
                GUILayout.EndArea();
            }

            // Player panel.
            var p = state.Player;
            GUILayout.BeginArea(new Rect(10, 230, 330, 210), GUI.skin.box);
            GUILayout.Label($"<b>{Hero}</b>   HP {p.Hp}/{p.MaxHp}   Guard {p.Block}");
            GUILayout.Label($"Energy {state.Energy}/{CombatState.StartingEnergy}   Turn {state.Turn}");
            GUILayout.Label("Pips (oldest first): " + (state.Pips.Pips.Count == 0 ? "none" : string.Join(" ", state.Pips.Pips.Select(PipColor))));
            HeroLine();
            GUILayout.Label(Statuses(p));
            GUILayout.Label($"Draw {state.Deck.DrawPile.Count}   Discard {state.Deck.Discard.Count}   Exhaust {state.Deck.Exhaust.Count}");
            if (state.IsOver)
            {
                GUILayout.Label(state.Won ? "<color=#88ff88><b>Victory</b></color>" : "<color=#ff6666><b>Defeat</b></color>");
                if (GUILayout.Button("Fight again")) NewFight(encounter);
            }
            else if (GUILayout.Button("End turn", GUILayout.Height(30)))
            {
                selected = null;
                state.EndPlayerTurn();
                if (!state.IsOver) state.StartPlayerTurn();
                Pull();
            }
            GUILayout.EndArea();

            // Log on the right.
            GUILayout.BeginArea(new Rect(350, 230, w - 360, 210), GUI.skin.box);
            logScroll = GUILayout.BeginScrollView(logScroll);
            foreach (var line in log.Skip(System.Math.Max(0, log.Count - 200))) GUILayout.Label(line);
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            // Hand along the bottom.
            var hand = state.Deck.Hand.ToList();
            float cw = Mathf.Min(170, (w - 20) / Mathf.Max(1, hand.Count));
            for (int i = 0; i < hand.Count; i++)
            {
                var c = hand[i];
                var r = new Rect(10 + i * cw, h - 200, cw - 8, 190);
                int cost = c.CurrentCost(state);
                string label = $"<b>{c.Definition.DisplayName}</b>\n<color=#aaaaaa>{c.Definition.Playstyle} · {c.Definition.Rarity}</color>\nCost {cost}\n\n{c.Definition.Text}";
                var style = new GUIStyle(GUI.skin.button) { wordWrap = true, richText = true, alignment = TextAnchor.UpperLeft };
                GUI.color = c == selected ? Color.yellow : cost > state.Energy ? Color.gray : Color.white;
                if (GUI.Button(r, label, style) && !state.IsOver)
                {
                    if (c.Definition.Target == CardTarget.One && state.LivingEnemies.Count() > 1) selected = c == selected ? null : c;
                    else { selected = c; PlayOn(c.Definition.Target == CardTarget.One ? state.LivingEnemies.FirstOrDefault() : null); }
                }
                GUI.color = Color.white;
            }
            if (selected != null) GUI.Label(new Rect(10, h - 225, 400, 22), $"Pick a target for {selected.Definition.DisplayName} (click the card again to cancel)");
        }

        private void HeroLine()
        {
            if (state.Psycho.Enabled) GUILayout.Label($"Cyberpsycho {state.Psycho.Meter}  (snap {state.Psycho.SnapChance:P0})   Hacks {state.Hacks.Count}/{state.Hacks.Slots}   Cyberware {state.Installs.Count}   Rage {state.Rage}");
            if (state.Cells.Enabled) GUILayout.Label($"Cells {state.Cells.Held}/{state.Cells.Max(state)}   Guns {string.Join(", ", state.Guns.Guns.Select(g => $"{g.Name} ({g.Ammo})"))}");
            if (state.Divinity.Enabled) GUILayout.Label(state.Divinity.Ascended ? $"<color=#ffdd66>ASCENDED ({state.Divinity.AscendedTurnsLeft})</color>" : $"Divinity {state.Divinity.Value}/{state.Divinity.Max}   Shades {state.Shades.Shades.Count}");
        }

        private static string PipColor(string pip)
        {
            switch (pip)
            {
                case "Fire": return "<color=#ff6633>Fire</color>";
                case "Water": return "<color=#3399ff>Water</color>";
                case "Earth": return "<color=#cc9944>Earth</color>";
                case "Lightning": return "<color=#ccccff>Lightning</color>";
                default: return pip;
            }
        }

        private static string Statuses(Combatant c)
        {
            if (c.Statuses.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var kv in c.Statuses)
                if (kv.Key == "Plating") sb.Append($"Plates {EnemyRoster.PlatesLeft(kv.Value)} ({kv.Value})  ");
                else sb.Append(kv.Key).Append(' ').Append(kv.Value).Append("  ");
            return sb.ToString();
        }
    }
}
