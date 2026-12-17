using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TTA.Combat;

namespace TTA.Effects
{
    /// <summary>
    /// Turns the sheet's effects text into steps.
    ///   Steps are separated by ";".
    ///   "Prefix args: Step" wraps the one step after the colon (Repeat 3:, IfStatus Burn:, IfPip Lightning 1:, On...:).
    ///   "ByHighestPip: Fire=Step | Water=Step" picks a branch.
    ///   "A + B" runs both as one step (inside Repeat, a random hit and its status land on the same enemy).
    /// Unknown names become UnknownStep (kept, warned about) so the sheet can run ahead of the code.
    /// </summary>
    public static class EffectParser
    {
        public sealed class Result
        {
            public readonly List<EffectStep> Steps = new List<EffectStep>();
            public readonly List<string> Warnings = new List<string>();
        }

        private delegate EffectStep Factory(Args a);

        private static readonly Dictionary<string, Factory> Factories = new Dictionary<string, Factory>(StringComparer.OrdinalIgnoreCase)
        {
            ["DealDamage"] = a => new DealDamage { Amount = a.Int(0), Element = a.Str(1) },
            ["DealDamageAll"] = a => new DealDamageAll { Amount = a.Int(0), Element = a.Str(1) },
            ["DealDamageRandom"] = a => new DealDamageRandom { Amount = a.Int(0), Element = a.Str(1) },
            ["DealDamageOthers"] = a => a.Str(1) == "Max" ? new DealDamageOthers { Amount = a.Int(0), Max = a.Int(2) } : new DealDamageOthers { Amount = a.Int(0), Element = a.Str(1) },
            ["DealDamageChain"] = a => new DealDamageChain { Amount = a.Int(0), Element = a.Str(1) },
            ["DealDamageAllPerSpent"] = a => new DealDamageAllPerSpent { PerPip = a.Int(0), Element = a.Str(1) },
            ["DealDamagePerConsumed"] = a => new DealDamagePerConsumed { PerStack = a.Int(0), Element = a.Str(1) },
            ["DealDamagePerPip"] = a => new DealDamagePerPip { PipElement = a.Str(0), PerPip = a.Int(1), Element = a.Str(2) },
            ["DealDamagePerCardsPlayed"] = a => new DealDamagePerCardsPlayed { PerCard = a.Int(0), Element = a.Str(1) },
            ["DealDamageIfCardsPlayed"] = a => new DealDamageIfCardsPlayed { Base = a.Int(0), Boosted = a.Int(1), Threshold = a.Int(2), Element = a.Str(3) },
            ["DealDamageAllFromGuard"] = a => new DealDamageAllFromGuard { Fraction = a.Float(0), Element = a.Str(1) },
            ["ApplyStatus"] = a => new ApplyStatus { Status = a.Str(0), Stacks = a.Int(1, 1) },
            ["ApplyStatusAll"] = a => new ApplyStatusAll { Status = a.Str(0), Stacks = a.Int(1, 1) },
            ["ApplyStatusSelf"] = a => new ApplyStatusSelf { Status = a.Str(0), Stacks = a.Int(1, 1) },
            ["MultiplyStatus"] = a => new MultiplyStatus { Status = a.Str(0), Factor = a.Int(1, 2) },
            ["ConsumeStatus"] = a => new ConsumeStatus { Status = a.Str(0) },
            ["AddStatusBonus"] = a => new AddStatusBonus { Status = a.Str(0), Bonus = a.Int(1, 1) },
            ["GainGuard"] = a => new GainGuard { Amount = a.Int(0) },
            ["GainGuardPerPip"] = a => new GainGuardPerPip { PipElement = a.Str(0), PerPip = a.Int(1, 1) },
            ["GainGuardFromDamage"] = a => new GainGuardFromDamage { Fraction = a.Float(0) },
            ["Draw"] = a => new Draw { Count = a.Int(0, 1) },
            ["Heal"] = a => new Heal { Amount = a.Int(0) },
            ["GainEnergyNextTurn"] = a => new GainEnergyNextTurn { Amount = a.Int(0, 1) },
            ["DiscountNext"] = a => new DiscountNext { Tag = a.Str(0), Amount = a.Int(1, 1) },
            ["AddPip"] = a => new AddPip { Element = a.Str(0), Amount = a.Int(1, 1) },
            ["SpendPips"] = a => new SpendPips { Element = a.Str(0) ?? "Any" },
            ["PreventFade"] = a => new PreventFade { Element = a.Str(0) },
            ["PreventFadePermanent"] = a => new PreventFadePermanent { Element = a.Str(0) },
            ["CostReducePerPip"] = a => new CostReducePerPip { Element = a.Str(0), PerPip = a.Int(1, 1), Min = a.Str(2) == "Min" ? a.Int(3) : 0 },
            ["DrawPerReaction"] = a => new DrawPerReaction { PerReaction = a.Int(0, 1) },
            ["NextCardAllReactions"] = a => new NextCardAllReactions(),
            ["RepeatOnNext"] = a => new RepeatOnNext(),
            ["RetainGuard"] = a => new RetainGuard { UpTo = a.Int(0) },
            ["SetGuardDecay"] = a => new SetGuardDecay { Mode = a.Str(0) ?? "Half" },
            ["MinCost"] = a => new MinCost { Floor = a.Int(0) },
            // Glitch
            ["StripGuard"] = a => a.Str(0) == "All" ? new StripGuard { All = true } : new StripGuard { Amount = a.Int(0) },
            ["FireQueue"] = a => new FireQueue { Times = a.Str(1) == "Twice" ? 2 : 1 },
            ["NextHackTwice"] = a => new NextHackTwice(),
            ["AddQueueSlot"] = a => new AddQueueSlot { Amount = a.Int(0, 1) },
            ["FillQueueWithLastHack"] = a => new FillQueueWithLastHack(),
            ["QueueFiresTwice"] = a => new QueueFiresTwice(),
            ["LockQueue"] = a => new LockQueue { Turns = a.Int(0, 1) },
            ["DealDamagePerInstalled"] = a => new DealDamagePerInstalled { PerItem = a.Int(0), Min = a.Str(1) == "Min" ? a.Int(2) : 0 },
            ["DealDamageIfInstalled"] = a => new DealDamageIfInstalled { Base = a.Int(0), Boosted = a.Int(1), AtLeast = a.Int(2, 1) },
            ["GainGuardPerInstalled"] = a => new GainGuardPerInstalled { PerItem = a.Int(0) },
            ["AttackBonus"] = a => new AttackBonus { Amount = a.Int(0) },
            ["GuardBonus"] = a => new GuardBonus { Amount = a.Int(0) },
            ["DiscountFirstCard"] = a => new DiscountFirstCard { Amount = a.Int(0, 1) },
            ["InstallTriggersTwice"] = a => new InstallTriggersTwice(),
            ["TriggerInstalled"] = a => new TriggerInstalled { Times = a.Int(0, 1) },
            ["DestroyRandomInstalled"] = a => new DestroyRandomInstalled { Count = a.Int(0, 1) },
            ["Psycho"] = a => new Psycho { Amount = a.Int(0) },
            ["Chill"] = a => new Chill { Amount = a.Int(0) },
            ["KeepHalfMeter"] = a => new KeepHalfMeter(),
            ["GainRage"] = a => new GainRage { Amount = a.Int(0) },
            ["AddRage"] = a => new AddRage(),
            ["KeepRage"] = a => new KeepRage(),
            ["GainGuardFromRage"] = a => new GainGuardFromRage(),
            ["LoseHP"] = a => new LoseHP { Amount = a.Int(0) },
            ["GainEnergy"] = a => new GainEnergy { Amount = a.Int(0, 1) },
            ["NextCardTwice"] = a => new NextCardTwice(),
            ["NextAttackAddsHPLost"] = a => new NextAttackAddsHPLost(),
            ["GainGuardIfLostHP"] = a => new GainGuardIfLostHP { Base = a.Int(0), Boosted = a.Int(1) },
            ["GainGuardIfBelowHalf"] = a => new GainGuardIfBelowHalf { Base = a.Int(0), Boosted = a.Int(1) },
            ["DealDamageIfHitLastTurn"] = a => new DealDamageIfHitLastTurn { Base = a.Int(0), Boosted = a.Int(1) },
            ["DamageReduction"] = a => new DamageReduction { Amount = a.Int(0) },
            ["DealDamageSplit"] = a => new DealDamageSplit { Total = a.Int(0) },
            ["LoseAllGuard"] = a => new LoseAllGuard(),
            // Rook
            ["GainCells"] = a => new GainCells { Amount = a.Int(0, 1) },
            ["SpendCells"] = a => new SpendCells { Amount = a.Int(0, int.MaxValue) },
            ["SpendCellsForCost"] = a => new SpendCellsForCost { UpTo = a.Int(0, 1) },
            ["DealDamageIfSpendCells"] = a => new DealDamageIfSpendCells { Base = a.Int(0), Boosted = a.Int(1), Cells = a.Int(2, 1) },
            ["DealDamagePerCell"] = a => new DealDamagePerCell { PerCell = a.Int(0) },
            ["DealDamagePerSpent"] = a => new DealDamagePerSpent { PerCell = a.Int(0) },
            ["GainGuardPerSpent"] = a => new GainGuardPerSpent { PerCell = a.Int(0) },
            ["GainGuardPerCell"] = a => new GainGuardPerCell { PerCell = a.Int(0) },
            ["MaxCells"] = a => new MaxCells { Bonus = a.Int(0) },
            ["CellsPerTurn"] = a => new CellsPerTurn { Amount = a.Int(0, 1) },
            ["Hardpoints"] = a => new HardpointSlots { Slots = a.Int(0, 2) },
            ["FireGuns"] = a => new FireGuns { Times = a.Int(0, 1) },
            ["FireThatGunFree"] = a => new FireThatGunFree(),
            ["AddAmmo"] = a => new AddAmmo { Amount = a.Str(0) == "All" ? a.Int(1, 1) : a.Int(0, 1) },
            ["RefillAmmo"] = a => new RefillAmmo(),
            ["InfiniteAmmo"] = a => new InfiniteAmmo(),
            ["DealDamageAllPerGun"] = a => new DealDamageAllPerGun { PerGun = a.Int(0) },
            ["DealDamageIfMountedThisTurn"] = a => new DealDamageIfMountedThisTurn { Base = a.Int(0), Boosted = a.Int(1) },
            ["DealDamagePierce"] = a => new DealDamagePierce { Amount = a.Int(0) },
            ["DealDamageIfGuard"] = a => new DealDamageIfGuard { Base = a.Int(0), Boosted = a.Int(1), Guard = a.Int(2) },
            ["DealDamageFromGuard"] = a => new DealDamageFromGuard { Factor = a.Float(0, 1f) },
            ["DealDamageFromLostLastTurn"] = a => new DealDamageFromLostLastTurn { Factor = a.Float(0, 1f) },
            // Theo
            ["GainDivinity"] = a => new GainDivinity { Amount = a.Int(0, 1) },
            ["GainDivinityNextTurn"] = a => new GainDivinityNextTurn { Amount = a.Int(0, 1) },
            ["DealDamagePerDivinity"] = a => new DealDamagePerDivinity { Per = a.Int(0, 1) },
            ["DealDamageAllPerDivinity"] = a => new DealDamageAllPerDivinity { Per = a.Int(0, 1) },
            ["Ascend"] = a => new Ascend(),
            ["AscensionLength"] = a => new AscensionLength { Extra = a.Int(0, 1) },
            ["KeepHalfDivinityAfterAscend"] = a => new KeepHalfDivinityAfterAscend(),
            ["SummonShade"] = a => new SummonShade { Damage = a.Int(0, 3), Turns = a.Int(1, 3) },
            ["ShadeBonus"] = a => new ShadeBonus { Amount = a.Int(0) },
            ["DealDamageIfUnhurt"] = a => new DealDamageIfUnhurt { Base = a.Int(0), Boosted = a.Int(1) },
            ["DealDamageIfNoGuard"] = a => new DealDamageIfNoGuard { Base = a.Int(0), Boosted = a.Int(1) },
            ["DealDamageIfBelowHalf"] = a => new DealDamageIfBelowHalf { Base = a.Int(0), Boosted = a.Int(1) },
            ["HealPerHit"] = a => new HealPerHit { PerHit = a.Int(0, 1) },
            ["HealFromDamage"] = a => new HealFromDamage { Fraction = a.Float(0, 0.5f) },
            ["DealDamagePerHPLostFight"] = a => new DealDamagePerHPLostFight { Per = a.Float(0, 0.5f) },
            ["OnceDeathSave"] = a => new OnceDeathSave { Hp = a.Int(0, 10) },
            ["NextAttackBonus"] = a => new NextAttackBonus { Amount = a.Int(0) },
            ["DrawNextTurn"] = a => new DrawNextTurn { Count = a.Int(0, 1) },
            ["CostZeroIfPips"] = a => new CostZeroIfPips { Element = a.Str(0), AtLeast = a.Int(1, 1) },
        };

        private static readonly Dictionary<string, TriggerKind> Triggers = new Dictionary<string, TriggerKind>(StringComparer.OrdinalIgnoreCase)
        {
            ["OnTurnStart"] = TriggerKind.TurnStart,
            ["OnTurnEnd"] = TriggerKind.TurnEnd,
            ["OnPlayCard"] = TriggerKind.PlayCard,
            ["OnPlayCost0"] = TriggerKind.PlayCost0,
            ["OnApplyStatus"] = TriggerKind.ApplyStatus,
            ["OnHackFire"] = TriggerKind.HackFire,
            ["OnSnap"] = TriggerKind.Snap,
            ["OnLoseHP"] = TriggerKind.LoseHp,
            ["OnMount"] = TriggerKind.Mount,
            ["OnSpendCells"] = TriggerKind.SpendCells,
            ["OnHit"] = TriggerKind.Hit,
            ["OnHitWithGuard"] = TriggerKind.HitWithGuard,
            ["OnAttackedOnce"] = TriggerKind.AttackedOnce,
            ["OnGainDivinity"] = TriggerKind.GainDivinity,
            ["OnAscend"] = TriggerKind.Ascend,
        };

        /// <summary>Names the parser builds, for the sheet's How to use tab and for tests.</summary>
        public static IEnumerable<string> KnownNames =>
            Factories.Keys.Concat(Triggers.Keys).Concat(new[] { "Repeat", "IfStatus", "IfPip", "ByHighestPip", "OnReaction", "Install", "IfQueue", "IfQueueFull", "QueueHack", "IfCells", "IfGuns", "Mount", "MountToken", "Tech", "OnKill", "IfUnhurtThisTurn", "IfUnhurtLastTurn", "TrialDamageThisTurn", "ThisTurn", "WhileDivinity" });

        public static Result Parse(string text)
        {
            var result = new Result();
            if (string.IsNullOrWhiteSpace(text)) return result;
            var parts = text.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            for (int i = 0; i < parts.Count; i++)
            {
                var s = parts[i];
                // "Tech Core|Legs: a; b; c" wraps every step after it, not just the next one.
                if (s.StartsWith("Tech ") && s.Contains(':'))
                {
                    int colon = s.IndexOf(':');
                    var tech = new Tech { Slot = s.Substring(5, colon - 5).Trim() };
                    var restText = string.Join("; ", new[] { s.Substring(colon + 1).Trim() }.Concat(parts.Skip(i + 1)));
                    var inner = Parse(restText);
                    tech.Steps.AddRange(inner.Steps);
                    result.Warnings.AddRange(inner.Warnings);
                    result.Steps.Add(tech);
                    break;
                }
                result.Steps.Add(ParseStep(s, result.Warnings));
            }
            return result;
        }

        private static EffectStep ParseStep(string s, List<string> warnings)
        {
            const string mostHp = " Target=MostHP";
            if (s.EndsWith(mostHp) && !s.Contains(':'))
                return new TargetMostHp { Step = ParseStep(s.Substring(0, s.Length - mostHp.Length).Trim(), warnings) };

            int colon = s.IndexOf(':');
            if (colon >= 0)
            {
                var head = new Args(s.Substring(0, colon));
                var rest = s.Substring(colon + 1).Trim();
                switch (head.Name)
                {
                    case "Repeat": return ParseRepeat(head.Str(0) ?? "2", ParseStep(rest, warnings), s, warnings);
                    case "IfCells": return new IfCells { AtLeast = head.Int(0, 1), Step = ParseStep(rest, warnings) };
                    case "IfGuns": return new IfGuns { AtLeast = head.Int(0, 1), Step = ParseStep(rest, warnings) };
                    case "Mount": return new Mount { Ammo = head.Str(0) == "Ammo" ? head.Int(1, 1) : 1, Step = ParseStep(rest, warnings) };
                    case "MountToken": return new Mount { Token = head.Str(0) ?? "Token", Ammo = head.Str(1) == "Ammo" ? head.Int(2, 1) : 1, Step = ParseStep(rest, warnings) };
                    case "OnKill": return new OnKill { Step = ParseStep(rest, warnings) };
                    case "IfUnhurtThisTurn": return new IfUnhurtThisTurn { Step = ParseStep(rest, warnings) };
                    case "IfUnhurtLastTurn": return new IfUnhurtLastTurn { Step = ParseStep(rest, warnings) };
                    case "TrialDamageThisTurn": return new TrialDamageThisTurn { Damage = head.Int(0), Step = ParseStep(rest, warnings) };
                    case "ThisTurn":
                        if (head.Str(0) == "OnEnemyDeath") return new OnTrigger { When = TriggerKind.EnemyDeathThisTurn, Step = ParseStep(rest, warnings) };
                        return Unknown(s, warnings);
                    case "WhileDivinity":
                        var inner = ParseStep(rest, warnings);
                        if (inner is AttackBonus bonus) return new WhileDivinity { AtLeast = head.Int(0, 5), AttackBonus = bonus.Amount };
                        return Unknown(s, warnings);
                    case "IfStatus": return new IfStatus { Status = head.Str(0), Step = ParseStep(rest, warnings) };
                    case "IfPip": return new IfPip { Element = head.Str(0), AtLeast = head.Int(1, 1), Step = ParseStep(rest, warnings) };
                    case "ByHighestPip": return ParseBranches(rest, warnings);
                    case "OnReaction": return new OnReaction { Step = ParseStep(rest, warnings) };
                    case "Install": return new Install { Step = ParseStep(rest, warnings) };
                    case "IfQueue": return new IfQueue { AtLeast = head.Int(0, 1), Step = ParseStep(rest, warnings) };
                    case "IfQueueFull": return new IfQueue { Full = true, Step = ParseStep(rest, warnings) };
                    case "QueueHack":
                        if (!Enum.TryParse(head.Str(0), true, out HackMode mode)) return Unknown(s, warnings);
                        return new QueueHack { Mode = mode, Turns = head.Int(1, 1), Step = ParseStep(rest, warnings) };
                }
                if (Triggers.TryGetValue(head.Name, out var kind))
                    return new OnTrigger { When = kind, Status = head.Str(0), Step = ParseStep(rest, warnings) };
                return Unknown(s, warnings);
            }

            if (s.Contains(" + "))
            {
                var seq = new Sequence();
                foreach (var part in s.Split(new[] { " + " }, StringSplitOptions.RemoveEmptyEntries))
                    seq.Steps.Add(ParseStep(part.Trim(), warnings));
                return seq;
            }

            var args = new Args(s);
            if (!Factories.TryGetValue(args.Name, out var factory)) return Unknown(s, warnings);
            try { return factory(args); }
            catch (FormatException) { warnings.Add($"Bad numbers in \"{s}\""); return new UnknownStep(s); }
        }

        private static EffectStep ParseRepeat(string arg, EffectStep step, string s, List<string> warnings)
        {
            var parts = arg.Split('+');
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int times)) return Unknown(s, warnings);
            var extra = RepeatExtra.None;
            if (parts.Length > 1)
            {
                if (parts[1] == "Guns") extra = RepeatExtra.PerGun;
                else if (parts[1] == "DivinityDiv3") extra = RepeatExtra.PerThreeDivinity;
                else return Unknown(s, warnings);
            }
            return new Repeat { Times = times, Extra = extra, Step = step };
        }

        private static EffectStep ParseBranches(string rest, List<string> warnings)
        {
            var step = new ByHighestPip();
            foreach (var branch in rest.Split('|'))
            {
                int eq = branch.IndexOf('=');
                if (eq < 0) { warnings.Add($"ByHighestPip branch without '=': \"{branch.Trim()}\""); continue; }
                step.Branches.Add(new ByHighestPip.Branch
                {
                    Element = branch.Substring(0, eq).Trim(),
                    Step = ParseStep(branch.Substring(eq + 1).Trim(), warnings),
                });
            }
            return step;
        }

        private static EffectStep Unknown(string s, List<string> warnings)
        {
            warnings.Add($"Not built yet: \"{s}\"");
            return new UnknownStep(s);
        }

        private sealed class Args
        {
            public readonly string Name;
            private readonly string[] values;

            public Args(string text)
            {
                var parts = text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                Name = parts.Length > 0 ? parts[0] : "";
                values = parts.Skip(1).ToArray();
            }

            public string Str(int i) => i < values.Length ? values[i] : null;

            public int Int(int i, int fallback = 0)
            {
                var v = Str(i);
                if (v == null) return fallback;
                if (v.Equals("all", StringComparison.OrdinalIgnoreCase)) return int.MaxValue;
                return int.Parse(v, CultureInfo.InvariantCulture);
            }

            public float Float(int i, float fallback = 0f)
            {
                var v = Str(i);
                return v == null ? fallback : float.Parse(v, CultureInfo.InvariantCulture);
            }
        }
    }
}
