using System.IO;
using System.Linq;
using NUnit.Framework;
using TTA.Combat;
using TTA.Game.Alpha;

namespace TTA.Tests
{
    /// <summary>The Lyra alpha run, played by a simple bot from the bundled sheet snapshot.</summary>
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

        static AlphaRun NewRun(ulong seed) => new AlphaRun(Data("Lyra.csv"), Data("Enemies.csv"), seed);

        [Test]
        public void BundledDataHasEveryAlphaCardAndEnemy()
        {
            var run = NewRun(1);
            Assert.IsEmpty(run.Warnings, string.Join("\n", run.Warnings));
            Assert.AreEqual(10, run.Deck.Count, "starter deck");
            foreach (var stop in run.Stops)
                foreach (var (enemy, _, _) in stop.Enemies)
                    Assert.IsTrue(run.EnemyDefs.Any(d => d.Id == enemy), enemy);
            var offer = run.RollOffer(false);
            Assert.AreEqual(3, offer.Distinct().Count());
            Assert.IsTrue(offer.All(c => c.Rarity != Cards.CardRarity.Starter));
        }

        [Test]
        public void BotPlaysWholeRuns([Values(1UL, 2UL, 3UL, 4UL, 5UL)] ulong seed)
        {
            var run = NewRun(seed);
            int guard = 0;
            while (!run.Finished && guard++ < 20)
            {
                if (run.Current.Kind == AlphaRun.StopKind.Rest) { run.Rest(); continue; }
                var s = run.StartFight();
                for (int turn = 0; turn < 60 && !s.IsOver; turn++)
                {
                    foreach (var c in s.Deck.Hand.ToList())
                        if (!s.IsOver && !StatusCards.IsUnplayable(c) && c.CurrentCost(s) <= s.Energy)
                            s.PlayCard(c, s.LivingEnemies.OrderBy(e => e.Hp).FirstOrDefault());
                    if (!s.IsOver) { s.EndPlayerTurn(); if (!s.IsOver) s.StartPlayerTurn(); }
                }
                Assert.IsTrue(s.IsOver, run.Current.Name + " should end");
                run.EndFight();
                if (run.Offer.Count > 0) run.TakeReward(run.Offer[0]);
            }
            Assert.IsTrue(run.Finished);
            TestContext.WriteLine($"seed {seed}: {(run.Won ? "won" : "lost at " + run.Current?.Name)} with {run.Hp} HP, deck {run.Deck.Count}");
        }
    }
}
