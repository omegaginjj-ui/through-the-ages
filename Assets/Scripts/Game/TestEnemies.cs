using System.Collections.Generic;
using TTA.Combat;

namespace TTA.Game
{
    /// <summary>
    /// Placeholder Hollowed enemies for the greybox fight until Game Design's enemy sheet exists.
    /// Numbers are rough, for playtesting the rules only.
    /// </summary>
    public static class TestEnemies
    {
        public sealed class Spec
        {
            public string Id; public int Hp; public bool Loop = true;
            public List<Intent> Moves = new List<Intent>();
        }

        public static readonly Spec HollowHusk = new Spec
        {
            Id = "Hollow Husk", Hp = 42,
            Moves = { new Intent { Kind = IntentKind.Attack, Amount = 9 }, new Intent { Kind = IntentKind.Block, Amount = 8 }, new Intent { Kind = IntentKind.Attack, Amount = 6, Times = 2 } },
        };

        public static readonly Spec HollowWisp = new Spec
        {
            Id = "Hollow Wisp", Hp = 26, Loop = false,
            Moves = { new Intent { Kind = IntentKind.Attack, Amount = 5 }, new Intent { Kind = IntentKind.Debuff, Status = "Vulnerable", Amount = 2 }, new Intent { Kind = IntentKind.Attack, Amount = 3, Times = 3 } },
        };

        public static readonly Spec HollowBrute = new Spec
        {
            Id = "Hollow Brute (elite)", Hp = 80,
            Moves = { new Intent { Kind = IntentKind.Buff, Status = "Strength", Amount = 2 }, new Intent { Kind = IntentKind.Attack, Amount = 14 }, new Intent { Kind = IntentKind.Attack, Amount = 7, Times = 2 } },
        };

        public static readonly Dictionary<string, Spec[]> Encounters = new Dictionary<string, Spec[]>
        {
            ["Husk + Wisp"] = new[] { HollowHusk, HollowWisp },
            ["Two Wisps"] = new[] { HollowWisp, HollowWisp },
            ["Brute (elite)"] = new[] { HollowBrute },
        };
    }
}
