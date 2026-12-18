using System.IO;
using System.Linq;
using NUnit.Framework;
using TTA.Combat;
using TTA.Game.Alpha;
using TTA.Run;

namespace TTA.Tests
{
    /// <summary>The Lyra alpha: map rules from the Map tab, and a bot walking whole runs from the bundled sheet snapshot.</summary>
    public class AlphaTests
    {
        static string Data(string name)
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (; dir != null; dir = dir.Parent)
            {
                var p = Path.Combine(dir.FullName, "Assets/Resources/Alpha/Data", name);
                if (File.Exists(p)) return File.ReadAllText(p);
            }
            return File.ReadAllText(Path.Combine("/home/user/through-the-ages/Assets/Resources/Alpha/Data", name));
        }

        static AlphaRun NewRun(ulong seed) => new AlphaRun(Data("Lyra.csv"), Data("Enemies.csv"), Data("Events.csv"), seed);

        [Test]
        public void BundledDataLoadsCleanly()
        {
            var run = NewRun(1);
            Assert.IsEmpty(run.Warnings, string.Join("\n", run.Warnings));
            Assert.AreEqual(10, run.Deck.Count, "starter deck");
            Assert.AreEqual(10, run.Events.Count, "any + Elemental Age events, minus the duel");
            Assert.IsNotNull(run.Map.Boss.Group);
            Assert.AreEqual(99, run.Gold);
        }

        [Test]
        public void MapFollowsTheMapTab([Values(1UL, 2UL, 3UL, 4UL, 5UL, 6UL, 7UL, 8UL)] ulong seed)
        {
            var map = new RunMap(new SeededRandom(seed));
            Assert.AreEqual(RunMap.Floors + 1, map.Rows.Count);
            for (int r = 0; r < RunMap.Floors; r++)
            {
                Assert.AreEqual(3, map.Rows[r].Count);
                foreach (var n in map.Rows[r])
                {
                    if (r < RunMap.Floors - 1) Assert.Contains(map.Rows[r + 1][n.Lane], n.Next, "straight link");
                    Assert.IsTrue(n.Next.All(m => System.Math.Abs(m.Lane - n.Lane) <= 1 || m.Kind == NodeKind.Boss));
                }
                if (r < RunMap.Floors - 1)
                {
                    int crossings = map.Rows[r].Sum(n => n.Next.Count(m => m.Lane != n.Lane));
                    Assert.That(crossings, Is.InRange(1, 2), $"floor {r + 1}");
                    for (int l = 0; l < 2; l++)
                        Assert.IsFalse(map.Rows[r][l].Next.Contains(map.Rows[r + 1][l + 1]) && map.Rows[r][l + 1].Next.Contains(map.Rows[r + 1][l]), "no X");
                }
            }
            Assert.IsTrue(map.Rows[0].All(n => n.Kind == NodeKind.Fight));
            Assert.IsTrue(map.Rows[7].All(n => n.Kind == NodeKind.Treasure));
            Assert.IsTrue(map.Rows[14].All(n => n.Kind == NodeKind.Rest));
            Assert.IsFalse(map.Rows.Take(4).SelectMany(x => x).Any(n => n.Kind == NodeKind.Elite || n.Kind == NodeKind.Rest), "no elite/rest before floor 5");
            Assert.IsFalse(map.Rows[13].Any(n => n.Kind == NodeKind.Rest));
            Assert.IsTrue(map.Rows.Skip(3).Take(4).SelectMany(x => x).Any(n => n.Kind == NodeKind.Shop), "shop on floors 4-7");
            Assert.IsTrue(map.Rows.Skip(9).Take(4).SelectMany(x => x).Any(n => n.Kind == NodeKind.Shop), "shop on floors 10-13");
            for (int r = 1; r < RunMap.Floors; r++)
                for (int l = 0; l < 3; l++)
                {
                    var below = map.Rows[r - 1][l].Kind; var here = map.Rows[r][l].Kind;
                    Assert.IsFalse(below == NodeKind.Shop && here == NodeKind.Shop, "no shop twice in a row");
                    Assert.IsFalse(below == NodeKind.Elite && here == NodeKind.Elite, "no elite twice in a row");
                }
        }

        [Test]
        public void EventsShopAndRestWork()
        {
            var run = NewRun(3);
            var bell = run.Events.First(e => e.Id == "ev.drowned_bell");
            run.Hp = 50;
            run.ChooseOption(bell.Options[0]);
            Assert.AreEqual(60, run.Hp);
            Assert.IsTrue(run.BossRevealed);
            var fight = run.ChooseOption(bell.Options[1]);
            Assert.AreEqual("ea.bell_wraith", fight.Members.Single().Enemy);

            var shrine = run.Events.First(e => e.Id == "ev.shrine_of_rites");
            run.ChooseOption(shrine.Options[0]);
            Assert.AreEqual("remove", run.PendingPick);
            int deck = run.Deck.Count;
            run.Pick(run.Deck[0]);
            Assert.AreEqual(deck - 1, run.Deck.Count);
            Assert.AreEqual(3, run.Offer.Count);
            Assert.IsTrue(run.Offer.All(c => c.Rarity == Cards.CardRarity.Uncommon));

            var shop = new Shop(run);
            Assert.AreEqual(5, shop.Slots.Count);
            Assert.AreEqual(1, shop.Slots.Count(s => s.Sale));
            run.Gold = 500;
            Assert.IsTrue(shop.Buy(shop.Slots[0]));
            Assert.IsTrue(shop.BuyRemoval());
            Assert.AreEqual(100, run.RemovalPrice, "removal +25 each use");
            Assert.IsFalse(shop.BuyRemoval(), "once per shop");

            var peddler = run.Events.First(e => e.Id == "ev.wandering_peddler");
            Assert.AreEqual(100, peddler.Options[0].GoldCost);
        }

        [Test]
        public void BotWalksWholeRuns([Values(1UL, 2UL, 3UL, 4UL, 5UL, 6UL)] ulong seed)
        {
            var run = NewRun(seed);
            var pick = new SeededRandom(seed);
            int steps = 0;
            while (!run.Finished && steps++ < 40)
            {
                var choices = run.Choices.ToList();
                var node = choices[pick.Range(0, choices.Count)];
                run.Enter(node);
                switch (node.Kind)
                {
                    case NodeKind.Fight: case NodeKind.Elite: case NodeKind.Boss: Fight(run, null, node.Kind); break;
                    case NodeKind.Rest: run.Rest(); break;
                    case NodeKind.Treasure: run.TakeReward(run.Offer.FirstOrDefault()); break;
                    case NodeKind.Shop: foreach (var s in run.CurrentShop.Slots) run.CurrentShop.Buy(s); break;
                    case NodeKind.Event:
                        if (run.CurrentEvent == null) break;
                        var opt = run.CurrentEvent.Options.First(o => o.GoldCost <= run.Gold);
                        var fight = run.ChooseOption(opt);
                        while (run.PendingPick != null) run.Pick(run.Deck[0]);
                        if (fight != null) Fight(run, fight, NodeKind.Elite);
                        else if (run.Offer.Count > 0) run.TakeReward(run.Offer[0]);
                        break;
                }
            }
            Assert.IsTrue(run.Finished, "run should end");
            Assert.IsEmpty(run.Warnings.Where(w => w.Contains("not built")), string.Join("\n", run.Warnings));
            TestContext.WriteLine($"seed {seed}: {(run.Won ? "won" : "lost on floor " + run.Floor)}, HP {run.Hp}, gold {run.Gold}, deck {run.Deck.Count}");
        }

        static void Fight(AlphaRun run, Enemies.EncounterBook.Group group, NodeKind kind)
        {
            var s = group != null ? run.StartFight(group, kind) : run.StartFight();
            for (int turn = 0; turn < 60 && !s.IsOver; turn++)
            {
                foreach (var c in s.Deck.Hand.ToList())
                    if (!s.IsOver && !StatusCards.IsUnplayable(c) && c.CurrentCost(s) <= s.Energy)
                        s.PlayCard(c, s.LivingEnemies.OrderBy(e => e.Hp).FirstOrDefault());
                if (!s.IsOver) { s.EndPlayerTurn(); if (!s.IsOver) s.StartPlayerTurn(); }
            }
            Assert.IsTrue(s.IsOver, "fight should end");
            run.EndFight();
            if (run.Offer.Count > 0) run.TakeReward(run.Offer[0]);
        }
    }
}
