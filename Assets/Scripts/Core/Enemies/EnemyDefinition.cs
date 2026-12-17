using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TTA.Combat;
using UnityEngine;

namespace TTA.Enemies
{
    /// <summary>
    /// One enemy as designed on the sheet's Enemies tab. Written by the importer; edit the sheet, not this asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Through the Ages/Enemy", fileName = "enemy")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public string Era;
        public string Region;
        [Tooltip("normal, elite or boss")] public string Tier;
        [Tooltip("native or hollowed")] public string Layer;
        [Tooltip("early, late, any or boss")] public string Floors;
        public int HpMin, HpMax;
        public bool Loop = true;
        public bool RandomStart;
        public List<Intent> Intents = new List<Intent>();
        public Intent Phase2Move;
        public List<Intent> Phase2Adds = new List<Intent>();
        [TextArea] public string HpText, PatternText, IntentsText, Passives, Encounter, Notes;
        [Tooltip("encounter_ids column: 'a x2; b / late: c' (groups split by ' / ', members by '; ')")]
        public string EncounterIds;
        public string Status;
        /// <summary>Parse warnings from the last ParseFromText (not saved).</summary>
        [NonSerialized] public List<string> Warnings = new List<string>();

        /// <summary>Fills the parsed fields from the sheet's text columns. Returns warnings.</summary>
        public List<string> ParseFromText()
        {
            var warnings = Warnings = new List<string>();
            ParseHp(HpText, out HpMin, out HpMax);
            var pattern = (PatternText ?? "").ToLowerInvariant();
            Loop = !pattern.StartsWith("random");
            RandomStart = pattern.Contains("random start");
            Intents.Clear(); Phase2Adds.Clear(); Phase2Move = null;
            if (Id == "ea.ashen_choir") return warnings;          // built by hand (EnemyRoster.BuildChoir)
            foreach (var raw in (IntentsText ?? "").Split(new[] { " | " }, StringSplitOptions.RemoveEmptyEntries))
            {
                var part = raw.Trim();
                if (part.StartsWith("Phase 2:"))
                {
                    // "Phase 2: The Chains Break: Strength 3, then cycle adds Flood: Rooted 1 + Attack 10"
                    var body = part.Substring(8).Trim();
                    int then = body.IndexOf(", then cycle adds ", StringComparison.Ordinal);
                    Phase2Move = ParseIntent(then >= 0 ? body.Substring(0, then) : body, warnings);
                    if (then >= 0) Phase2Adds.Add(ParseIntent(body.Substring(then + 18), warnings));
                    continue;
                }
                Intents.Add(ParseIntent(part, warnings));
            }
            return warnings;
        }

        public static Intent ParseIntent(string text, List<string> warnings)
        {
            var intent = new Intent { Kind = IntentKind.Steps };
            text = text.Trim();
            if (text.StartsWith("Telegraph "))
            {
                int colon = text.IndexOf(':');
                int.TryParse(text.Substring(10, colon - 10).Trim(), out intent.Telegraph);
                text = text.Substring(colon + 1).Trim();
            }
            int c = text.IndexOf(':');
            intent.Name = c >= 0 ? text.Substring(0, c).Trim() : text;
            var steps = c >= 0 ? text.Substring(c + 1).Trim() : text;
            int note = steps.IndexOf(" (", StringComparison.Ordinal);                  // "(warned a turn early)"
            bool condition = note >= 0 && System.Text.RegularExpressions.Regex.IsMatch(steps.Substring(note + 2), @"^(only )?if ");   // Summon conditions stay
            if (note >= 0 && steps.EndsWith(")") && !condition) steps = steps.Substring(0, note);
            intent.Steps = EnemyStepParser.Parse(steps, warnings);
            return intent;
        }

        /// <summary>"20-22" / "180" / "200 + 4 chains x 20" / "3 voices x 50 (150)": the main body's HP range.</summary>
        public static void ParseHp(string text, out int min, out int max)
        {
            min = max = 0;
            if (string.IsNullOrWhiteSpace(text)) return;
            var t = text.Trim();
            if (t.Contains(" x "))
            {
                var nums = new string(t.Split('(')[0].Split(new[] { " x " }, StringSplitOptions.None)[1].TakeWhile(char.IsDigit).ToArray());
                if (!t.Contains("+")) { min = max = int.Parse(nums); return; }  // per-voice HP
            }
            var first = t.Split(' ')[0];
            var range = first.Split('-');
            int.TryParse(range[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out min);
            max = range.Length > 1 && int.TryParse(range[1], out var hi) ? hi : min;
        }
    }
}
