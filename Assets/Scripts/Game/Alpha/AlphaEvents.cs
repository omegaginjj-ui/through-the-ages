using System;
using System.Collections.Generic;
using System.Linq;
using TTA.Data;

namespace TTA.Game.Alpha
{
    /// <summary>One event from the sheet's Events tab: "Label: step; step | Label: step".</summary>
    public sealed class EventDef
    {
        public string Id, Name, Era, Text;
        public List<EventOption> Options = new List<EventOption>();

        public static List<EventDef> Load(string csv)
        {
            var list = new List<EventDef>();
            foreach (var r in SheetLoader.Rows(csv, out _))
            {
                var e = new EventDef { Id = r["id"], Name = r["name"], Era = r["era"], Text = r["text"] };
                foreach (var raw in r["choices"].Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var part = raw.Trim();
                    int colon = part.IndexOf(':');
                    var label = colon >= 0 ? part.Substring(0, colon).Trim() : part;
                    var steps = colon >= 0 ? part.Substring(colon + 1).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToList() : new List<string>();
                    e.Options.Add(new EventOption { Label = label, Steps = steps });
                }
                list.Add(e);
            }
            return list;
        }
    }

    public sealed class EventOption
    {
        public string Label;
        public List<string> Steps = new List<string>();
        /// <summary>Gold this option costs up front (a "Gold -N" step), so the screen can grey it out.</summary>
        public int GoldCost => Steps.Select(s => s.Split(' ')).Where(p => p.Length > 1 && p[0] == "Gold" && p[1].StartsWith("-"))
            .Select(p => int.TryParse(p[1], out var n) ? -n : 0).Sum();
        /// <summary>Plain-English summary of the steps, shown under the button.</summary>
        public string Describe() => string.Join(", ", Steps.Select(DescribeStep).Where(s => s.Length > 0));

        public static string DescribeStep(string step)
        {
            var p = step.Split(' ');
            string a(int i) => i < p.Length ? p[i] : "";
            switch (p[0])
            {
                case "Gold": return a(1).StartsWith("-") ? $"pay {a(1).Substring(1)} gold" : $"gain {a(1).TrimStart('+')} gold";
                case "Hp": return a(1).StartsWith("-") ? $"lose {a(1).Substring(1)} HP" : $"gain {a(1).TrimStart('+')} HP";
                case "MaxHp": return a(1).StartsWith("-") ? $"lose {a(1).Substring(1)} max HP" : $"gain {a(1).TrimStart('+')} max HP";
                case "Heal": return $"heal {a(1)}";
                case "HealPct": return $"heal {a(1)}% of max HP";
                case "Card": return $"add a random {a(1)} card";
                case "ChooseCard": return a(1) == "elite" ? "choose 1 of 3 cards (better odds)" : a(1) == "any" ? "choose 1 of 3 cards" : $"choose 1 of 3 {a(1)} cards";
                case "CardOtherHero": return "add a card from another hero (Lyra card in the alpha)";
                case "Remove": return "remove a card";
                case "Duplicate": return "copy a card";
                case "AddCard": return $"add a {a(1)} curse";
                case "Fight": return "fight";
                case "Relic": return $"a {a(1)} relic (relics come in a later build)";
                case "RevealBoss": return "learn the boss";
                case "SkipNextCardReward": return "skip your next card reward";
                case "RelicAtNextRest": return "a relic at the next rest (later build)";
                case "Chance": return "a gamble";
                default: return step;
            }
        }
    }
}
