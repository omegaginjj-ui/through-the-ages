using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TTA.Combat
{
    /// <summary>One piece of an enemy intent ("Attack 6x2", "GuardAll 5", "Sapped 1"...). Enemies Tab vocabulary, How to use rows 65-71.</summary>
    [Serializable]
    public abstract class EnemyStep
    {
        public abstract void Apply(CombatState s, Combatant self);
        public virtual string Show(CombatState s, Combatant self) => GetType().Name;
    }

    [Serializable] public sealed class EnemyAttack : EnemyStep
    {
        public int Amount, Times = 1;
        public override void Apply(CombatState s, Combatant self)
        {
            for (int i = 0; i < Math.Max(1, Times); i++) s.Enqueue(new EnemyAttackAction(self, s.Roster.ScaleDamage(Amount)));
        }
        public override string Show(CombatState s, Combatant self)
        {
            int per = s.Modifiers.ModifyDamage(self, s.Player, s.Roster.ScaleDamage(Amount));
            return Times > 1 ? $"Attack {per}x{Times}" : $"Attack {per}";
        }
    }

    [Serializable] public sealed class EnemyGuard : EnemyStep
    {
        public int Amount; public bool All;
        public override void Apply(CombatState s, Combatant self)
        {
            foreach (var e in All ? s.LivingEnemies.ToList() : new List<Combatant> { self }) s.Enqueue(new BlockAction(e, Amount));
        }
        public override string Show(CombatState s, Combatant self) => All ? $"Guard all {Amount}" : $"Guard {Amount}";
    }

    [Serializable] public sealed class EnemyStatus : EnemyStep
    {
        public string Status; public int Amount; public bool OnPlayer, AllEnemies;
        public override void Apply(CombatState s, Combatant self)
        {
            if (OnPlayer) { s.Player.AddStatus(Status, Amount); s.Log(new CombatEvent(CombatEventKind.Status, self.Id, s.Player.Id, Amount, Status)); return; }
            foreach (var e in AllEnemies ? s.LivingEnemies.ToList() : new List<Combatant> { self }) e.AddStatus(Status, Amount);
        }
        public override string Show(CombatState s, Combatant self) => OnPlayer ? $"{Status} {Amount}" : AllEnemies ? $"{Status} all +{Amount}" : $"{Status} +{Amount}";
    }

    [Serializable] public sealed class EnemyHeal : EnemyStep
    {
        public int Amount; public bool All;
        public override void Apply(CombatState s, Combatant self)
        {
            foreach (var e in All ? s.LivingEnemies.ToList() : new List<Combatant> { self }) s.Enqueue(new HealAction(e, Amount));
        }
        public override string Show(CombatState s, Combatant self) => All ? $"Heal all {Amount}" : $"Heal {Amount}";
    }

    [Serializable] public sealed class EnemySummon : EnemyStep
    {
        public string Name; public int Count = 1; public int OnlyIfFewerThan;
        /// <summary>"(only if no Acolyte alive; else Ashen Verse)": the move to use instead when the summon is blocked.</summary>
        public string Else;

        bool Blocked(CombatState s) => OnlyIfFewerThan > 0 && s.LivingEnemies.Count(e => s.Roster.NameOf(e) == Name) >= OnlyIfFewerThan;
        [NonSerialized] Intent elseSteps;
        /// <summary>"else Ashen Verse" names another move; "else Guard 10" is steps of its own.</summary>
        Intent Fallback(CombatState s, Combatant self)
        {
            if (string.IsNullOrEmpty(Else)) return null;
            var named = s.Brains.TryGetValue(self, out var b) ? b.Moves.FirstOrDefault(m => m.Name == Else && !m.Steps.Contains(this)) : null;
            return named ?? (elseSteps ??= TTA.Enemies.EnemyDefinition.ParseIntent("Else: " + Else, null));
        }

        public override void Apply(CombatState s, Combatant self)
        {
            if (Blocked(s))
            {
                var alt = Fallback(s, self);
                if (alt != null) foreach (var step in alt.Steps) { step.Apply(s, self); s.Queue.ResolveAll(s); }
                return;
            }
            for (int i = 0; i < Count && !Blocked(s); i++) s.Roster.Summon(s, Name);
        }
        public override string Show(CombatState s, Combatant self)
        {
            if (Blocked(s) && Fallback(s, self) is Intent alt)
                return alt == elseSteps ? string.Join(" + ", alt.Steps.Select(x => x.Show(s, self)).Where(t => !string.IsNullOrEmpty(t))) : alt.Show(s, self);
            return Count > 1 ? $"Summon {Count} {Name}" : $"Summon {Name}";
        }
    }

    [Serializable] public sealed class EnemyAddCard : EnemyStep
    {
        public string Card; public int Count = 1; public string Pile = "discard";
        public override void Apply(CombatState s, Combatant self)
        {
            for (int i = 0; i < Count; i++)
            {
                var c = StatusCards.Make(Card);
                if (Pile == "draw") { s.Deck.DrawPile.Insert(s.CombatRng.Range(0, s.Deck.DrawPile.Count + 1), c); }
                else s.Deck.Discard.Add(c);
            }
            s.Log(new CombatEvent(CombatEventKind.Status, self.Id, s.Player.Id, Count, Card + " card"));
        }
        public override string Show(CombatState s, Combatant self) => $"Add {Count} {Card}";
    }

    /// <summary>The Static: removes N random cards from your draw pile for the rest of the fight.</summary>
    [Serializable] public sealed class EnemyErase : EnemyStep
    {
        public int Count = 1;
        public override void Apply(CombatState s, Combatant self)
        {
            for (int i = 0; i < Count && s.Deck.DrawPile.Count > 0; i++)
            {
                int pick = s.CombatRng.Range(0, s.Deck.DrawPile.Count);
                s.Deck.Erased.Add(s.Deck.DrawPile[pick]);
                s.Deck.DrawPile.RemoveAt(pick);
            }
        }
        public override string Show(CombatState s, Combatant self) => $"Erase {Count}";
    }

    /// <summary>Repair Swarm: "Each Drone gives 5 Guard to the Mother".</summary>
    [Serializable] public sealed class EnemyGuardPerHelper : EnemyStep
    {
        public string Helper; public int Amount;
        public override void Apply(CombatState s, Combatant self)
        {
            int n = s.LivingEnemies.Count(e => s.Roster.NameOf(e) == Helper);
            if (n > 0) s.Enqueue(new BlockAction(self, Amount * n));
        }
        public override string Show(CombatState s, Combatant self) => $"Guard {Amount} per {Helper}";
    }

    /// <summary>Code-only step for boss bookkeeping (the Choir resets Verses when the Crescendo fires). Not shown.</summary>
    [Serializable] public sealed class EnemyHook : EnemyStep
    {
        [NonSerialized] public Action<CombatState, Combatant> Run;
        public override void Apply(CombatState s, Combatant self) => Run?.Invoke(s, self);
        public override string Show(CombatState s, Combatant self) => "";
    }

    [Serializable] public sealed class EnemyStripGuard : EnemyStep
    {
        public override void Apply(CombatState s, Combatant self) => s.Player.LoseAllBlock();
        public override string Show(CombatState s, Combatant self) => "Remove your Guard";
    }

    /// <summary>Keeps sheet text the code doesn't know yet, and warns when it runs.</summary>
    [Serializable] public sealed class EnemyUnknown : EnemyStep
    {
        public string Raw;
        public override void Apply(CombatState s, Combatant self) => UnityEngine.Debug.LogWarning($"[{self.Id}] enemy step not built yet: {Raw}");
        public override string Show(CombatState s, Combatant self) => Raw;
    }

    public static class EnemyStepParser
    {
        static readonly string[] PlayerDebuffs = { "Sapped", "Exposed", "Rooted", "Vulnerable" };

        /// <summary>"Sapped 1 + Attack 3" -> steps. Unknown text becomes EnemyUnknown and a warning.</summary>
        public static List<EnemyStep> Parse(string text, List<string> warnings)
        {
            var steps = new List<EnemyStep>();
            if (string.IsNullOrWhiteSpace(text)) return steps;
            foreach (var raw in text.Split(new[] { " + " }, StringSplitOptions.RemoveEmptyEntries))
            {
                var s = raw.Trim();
                var step = ParseOne(s);
                if (step is EnemyUnknown) warnings?.Add($"Enemy step not built yet: \"{s}\"");
                steps.Add(step);
            }
            return steps;
        }

        static EnemyStep ParseOne(string s)
        {
            if (s.StartsWith("remove all your Guard", StringComparison.OrdinalIgnoreCase)) return new EnemyStripGuard();
            var per = System.Text.RegularExpressions.Regex.Match(s, @"^Each (\w[\w ]*?) gives (\d+) Guard");
            if (per.Success) return new EnemyGuardPerHelper { Helper = per.Groups[1].Value, Amount = int.Parse(per.Groups[2].Value) };
            var parts = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return new EnemyUnknown { Raw = s };
            string name = parts[0];
            int Num(int i, int fallback = 0) => i < parts.Length && int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : fallback;

            switch (name)
            {
                case "Attack":
                {
                    var arg = parts.Length > 1 ? parts[1] : "0";
                    var x = arg.Split('x');
                    if (!int.TryParse(x[0], out int amount)) break;
                    int times = x.Length > 1 && int.TryParse(x[1], out int t) ? t : 1;
                    return new EnemyAttack { Amount = amount, Times = times };
                }
                case "Guard": return new EnemyGuard { Amount = Num(1) };
                case "GuardAll": return new EnemyGuard { Amount = Num(1), All = true };
                case "Strength": return new EnemyStatus { Status = "Strength", Amount = Num(1, 1) };
                case "StrengthAll": return new EnemyStatus { Status = "Strength", Amount = Num(1, 1), AllEnemies = true };
                case "Heal": return new EnemyHeal { Amount = Num(1) };
                case "HealAll": return new EnemyHeal { Amount = Num(1), All = true };
                case "Erase": return new EnemyErase { Count = Num(1, 1) };
                case "AddCard": return new EnemyAddCard { Card = parts.Length > 1 ? parts[1] : "Ash", Count = Num(2, 1), Pile = parts.Length > 3 ? parts[3] : "discard" };
                case "Summon":
                {
                    // "Summon Ashen Acolyte (if fewer than 2)" / "Summon 2 Drones"
                    var body = s.Substring(6).Trim();
                    int only = 0;
                    string alt = null;
                    int paren = body.IndexOf('(');
                    if (paren >= 0)
                    {
                        var cond = body.Substring(paren).Trim('(', ')', ' ');
                        int els = cond.IndexOf("else ", StringComparison.Ordinal);
                        if (els >= 0) { alt = cond.Substring(els + 5).Trim(); cond = cond.Substring(0, els); }
                        var digits = new string(cond.Where(char.IsDigit).ToArray());
                        if (digits.Length > 0) only = int.Parse(digits);
                        else if (cond.Contains("none") || cond.Contains("if no ")) only = 1;
                        body = body.Substring(0, paren).Trim();
                    }
                    int count = 1;
                    var first = body.Split(' ')[0];
                    if (int.TryParse(first, out int c)) { count = c; body = body.Substring(first.Length).Trim(); }
                    if (count > 1 && body.EndsWith("s")) body = body.Substring(0, body.Length - 1);
                    return new EnemySummon { Name = body, Count = count, OnlyIfFewerThan = only, Else = alt };
                }
            }
            if (PlayerDebuffs.Contains(name)) return new EnemyStatus { Status = name, Amount = Num(1, 1), OnPlayer = true };
            return new EnemyUnknown { Raw = s };
        }
    }
}
