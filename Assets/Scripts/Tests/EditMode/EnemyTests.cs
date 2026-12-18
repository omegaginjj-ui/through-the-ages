using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TTA.Cards;
using TTA.Combat;
using TTA.Enemies;
using TTA.Run;

namespace TTA.Tests
{
    /// <summary>The Enemies tab: parsing, act scaling, player debuffs, status cards and the hand-coded passives.</summary>
    public class EnemyTests
    {
        static readonly List<EnemyDefinition> Sheet = EnemySheet.All();
        static EnemyDefinition Def(string id) => Sheet.First(d => d.Id == id);

        static CombatState Fight(int act = 1, int deckSize = 20, ulong seed = 7)
        {
            var filler = TestKit.Card("test.filler", 1, "GainGuard 1", CardType.Skill);
            var s = new CombatState(new Combatant("lyra", 70), new List<Combatant>(),
                Enumerable.Range(0, deckSize).Select(_ => TestKit.Instance(filler)), new RunRandom(seed));
            s.Roster.Act = act;
            s.Roster.AddToLibrary(Sheet);
            return s;
        }

        static void ForceNext(CombatState s, Combatant e, string intentText) =>
            s.Brains[e].Override(EnemyDefinition.ParseIntent(intentText, null));

        [Test]
        public void EveryRowParsesWithoutWarnings()
        {
            foreach (var d in Sheet)
            {
                Assert.IsEmpty(d.Warnings, d.Id + ": " + string.Join("; ", d.Warnings));
                Assert.Greater(d.HpMin, 0, d.Id);
                if (d.Id != "ea.ashen_choir") Assert.IsNotEmpty(d.Intents, d.Id);
            }
        }

        [Test]
        public void ParsesHpPatternTelegraphAndPhase2()
        {
            var witch = Def("ea.hedge_witch");
            Assert.AreEqual((20, 22), (witch.HpMin, witch.HpMax));
            Assert.IsTrue(witch.RandomStart);
            Assert.AreEqual(36, Def("ea.ashen_choir").HpMin);
            Assert.AreEqual(240, Def("mh.chained_titan").HpMin);

            var titan = Def("ea.drowned_titan");
            var slam = titan.Intents.Single(i => i.Name == "Tidal Slam");
            Assert.AreEqual(1, slam.Telegraph);
            Assert.AreEqual("The Chains Break", titan.Phase2Move.Name);
            Assert.AreEqual("Flood", titan.Phase2Adds.Single().Name);
            Assert.AreEqual(2, Def("ef.admiral_kessick").Intents.Single(i => i.Name == "Orbital Strike").Telegraph);
        }

        [Test]
        public void ActScalingRoundsDown()
        {
            var s = Fight(act: 2);
            var e = s.Roster.Spawn(s, Def("ea.drowned_titan"));
            Assert.AreEqual(182, e.MaxHp);                  // 130 x 1.4
            ForceNext(s, e, "Hit: Attack 7");               // 7 x 0.9 = 6.3 -> 6 (Balance report 6)
            s.StartPlayerTurn(); s.Player.ClearBlock();
            s.EndPlayerTurn();
            Assert.AreEqual(70 - 6, s.Player.Hp);
        }

        [Test]
        public void StrengthAddsToEachHitAndExposedMultiplies()
        {
            var s = Fight();
            var e = s.Roster.Spawn(s, Def("ea.stormhound_alpha"));
            e.AddStatus("Strength", 2);
            s.Player.AddStatus(CombatState.Exposed, 1);
            ForceNext(s, e, "Snap: Attack 6x2");
            s.StartPlayerTurn(); s.Player.ClearBlock();
            s.EndPlayerTurn();
            Assert.AreEqual(70 - 2 * 9, s.Player.Hp);       // act 1: 6 x 0.7 -> 4, + 2 Strength, x 1.5 Exposed = 9 per hit
            Assert.AreEqual(0, s.Player.GetStatus(CombatState.Exposed), "Exposed held from before ticks down");
        }

        [Test]
        public void DebuffAppliedThisEnemyTurnLastsThroughNextPlayerTurn()
        {
            var s = Fight();
            var e = s.Roster.Spawn(s, Def("ea.saltmere_wrecker"));
            ForceNext(s, e, "Cast Net: Rooted 1 + Guard 6");
            s.StartPlayerTurn();
            s.EndPlayerTurn();
            Assert.AreEqual(1, s.Player.GetStatus(CombatState.Rooted));
            s.StartPlayerTurn();
            Assert.AreEqual(CombatState.HandSize - 1, s.Deck.Hand.Count, "Rooted draws one fewer");
            ForceNext(s, e, "Wait: Guard 1");
            s.EndPlayerTurn();
            Assert.AreEqual(0, s.Player.GetStatus(CombatState.Rooted));
        }

        [Test]
        public void SappedCutsAttackCardsByAQuarter()
        {
            var s = Fight();
            var e = s.Roster.Spawn(s, Def("ea.stormhound_alpha"));
            int hp = e.Hp;
            s.Player.AddStatus(CombatState.Sapped, 1);
            TestKit.Play(s, TestKit.Card("test.hit", 0, "DealDamage 10"), e);
            Assert.AreEqual(hp - 7, e.Hp);
        }

        [Test]
        public void AshBurnsAtEndOfTurnAndBrineIsUnplayable()
        {
            var s = Fight();
            var e = s.Roster.Spawn(s, Def("ea.hedge_witch"));
            ForceNext(s, e, "Wait: Guard 1");
            s.StartPlayerTurn();
            var brine = StatusCards.Make("Brine");
            s.Deck.Hand.Add(brine);
            Assert.IsFalse(s.PlayCard(brine, null));
            s.Deck.Hand.Add(StatusCards.Make("Ash"));
            s.Player.ClearBlock();
            s.EndPlayerTurn();
            Assert.AreEqual(68, s.Player.Hp);
            Assert.IsTrue(s.Deck.Exhaust.Any(c => c.Definition.Id == StatusCards.AshId));
        }

        [Test]
        public void AddCardPutsStatusCardsInTheDiscard()
        {
            var s = Fight();
            var e = s.Roster.Spawn(s, Def("ea.bell_wraith"));
            ForceNext(s, e, "Undertow: Attack 10 + AddCard Brine 2 discard");
            s.StartPlayerTurn();
            s.EndPlayerTurn();
            Assert.AreEqual(2, s.Deck.Discard.Count(c => c.Definition.DisplayName == "Brine"));
        }

        [Test]
        public void HollowBrineResurfacesOnceAndKeepsTheFightGoing()
        {
            var s = Fight();
            var e = s.Roster.Spawn(s, Def("ea.hollow_brine"));
            var nuke = TestKit.Card("test.nuke", 0, "DealDamage 99");
            s.StartPlayerTurn();
            TestKit.Play(s, nuke, e);
            Assert.IsTrue(e.IsDead);
            Assert.IsFalse(s.IsOver, "waiting to Resurface");
            s.EndPlayerTurn();
            Assert.IsFalse(e.IsDead);
            Assert.AreEqual(12, e.Hp);
            s.StartPlayerTurn();
            TestKit.Play(s, nuke, e);
            Assert.IsTrue(s.Won);
        }

        [Test]
        public void DrownedTitanEntersPhase2AtHalfHp()
        {
            var s = Fight();
            var e = s.Roster.Spawn(s, Def("ea.drowned_titan"));
            s.StartPlayerTurn();
            TestKit.Play(s, TestKit.Card("test.big", 0, "DealDamage 65"), e);
            Assert.AreEqual("The Chains Break", s.IntentOf(e).Name);
            s.EndPlayerTurn();
            Assert.AreEqual(2, e.GetStatus("Strength"));
            Assert.IsTrue(s.Brains[e].Moves.Any(m => m.Name == "Flood"));
        }

        [Test]
        public void TelegraphWarnsBeforeTheMoveIsShown()
        {
            var s = Fight(seed: 3);
            var e = s.Roster.Spawn(s, Def("ea.drowned_titan"));   // cycle: Chain Swing, Undertow, Brace, Tidal Slam
            for (int t = 0; t < 4 && !s.IsOver; t++) { s.StartPlayerTurn(); s.Player.GainBlock(100); s.EndPlayerTurn(); }
            var warn = s.Events.Where(ev => ev.Kind == CombatEventKind.Telegraph).ToList();
            Assert.IsNotEmpty(warn);
            Assert.AreEqual("Tidal Slam", warn[0].Detail);
        }

        [Test]
        public void AshenChoirBuildsThreeVoicesAndCrescendoComes()
        {
            var s = Fight();
            s.Roster.Spawn(s, Def("ea.ashen_choir"));
            Assert.AreEqual(3, s.Enemies.Count);
            Assert.IsTrue(s.Enemies.All(v => v.MaxHp == 36));
            bool sawCrescendo = false;
            for (int t = 0; t < 5; t++)
            {
                s.StartPlayerTurn(); s.Player.GainBlock(200); s.Player.Revive(70);
                sawCrescendo |= s.Enemies.Any(v => s.IntentOf(v)?.Name == "Crescendo");
                s.EndPlayerTurn();
            }
            Assert.IsTrue(sawCrescendo, "3 voices reach 10 Verses after 4 enemy turns");
        }

        [Test]
        public void DiscordKnocksVersesBack()
        {
            var s = Fight();
            s.Roster.Spawn(s, Def("ea.ashen_choir"));
            s.Roster.Verses = 5;
            s.StartPlayerTurn();
            TestKit.Play(s, TestKit.Card("test.small", 0, "DealDamage 11"), s.Enemies[0]);
            Assert.AreEqual(5, s.Roster.Verses);
            TestKit.Play(s, TestKit.Card("test.big", 0, "DealDamage 12"), s.Enemies[1]);
            Assert.AreEqual(3, s.Roster.Verses);
        }

        [Test]
        public void FalterSkipsTheOtherVoicesNextMoveWithoutAdvancingTheirCycle()
        {
            var s = Fight();
            s.Roster.Spawn(s, Def("ea.ashen_choir"));
            var alto = s.Enemies[0]; var tenor = s.Enemies[1];
            var tenorNext = s.IntentOf(tenor);
            s.StartPlayerTurn();
            TestKit.Play(s, TestKit.Card("test.nuke", 0, "DealDamage 99"), alto);
            Assert.AreEqual("Falter", s.IntentOf(tenor).Name);
            s.Player.GainBlock(100);
            int hp = s.Player.Hp;
            s.EndPlayerTurn();
            Assert.AreEqual(hp, s.Player.Hp, "faltering voices do nothing");
            Assert.AreSame(tenorNext, s.IntentOf(tenor), "cycle didn't advance");
        }

        [Test]
        public void FalterDelaysAPendingCrescendoInsteadOfCancellingIt()
        {
            var s = Fight();
            s.Roster.Spawn(s, Def("ea.ashen_choir"));
            var alto = s.Enemies[0]; var tenor = s.Enemies[1];
            s.Roster.Verses = 9;
            s.StartPlayerTurn(); s.Player.GainBlock(200);
            s.EndPlayerTurn();                                   // +3 Verses -> 12: Crescendo queued on the Alto
            Assert.AreEqual("Crescendo", s.IntentOf(alto).Name);
            Assert.AreEqual(12, s.Roster.Verses, "no reset until it fires");

            s.StartPlayerTurn(); s.Player.GainBlock(200);
            TestKit.Play(s, TestKit.Card("test.nuke", 0, "DealDamage 99"), tenor);
            Assert.AreEqual("Falter", s.IntentOf(alto).Name);
            s.EndPlayerTurn();
            Assert.AreEqual("Crescendo", s.IntentOf(alto).Name, "still shown after faltering");

            s.StartPlayerTurn(); s.Player.GainBlock(200);
            s.EndPlayerTurn();
            Assert.IsTrue(s.Events.Any(e => e.Detail == "Verses reset"));
            Assert.AreNotEqual("Crescendo", s.IntentOf(alto).Name);
        }

        [Test]
        public void PrecentorOnlySummonsWithNoAcolyteAlive()
        {
            var s = Fight();
            var p = s.Roster.Spawn(s, Def("ea.choir_precentor"));
            var hymn = Def("ea.choir_precentor").Intents.First(i => i.Name == "Lead the Hymn");
            s.Brains[p].Override(hymn);
            Assert.AreEqual("Lead the Hymn: Summon Ashen Acolyte", hymn.Show(s, p));
            s.StartPlayerTurn(); s.EndPlayerTurn();
            Assert.AreEqual(1, s.LivingEnemies.Count(e => s.Roster.NameOf(e) == "Ashen Acolyte"));

            s.Brains[p].Override(hymn);
            Assert.AreEqual("Lead the Hymn: Guard 10", hymn.Show(s, p));
            s.StartPlayerTurn();
            s.EndPlayerTurn();
            Assert.AreEqual(1, s.LivingEnemies.Count(e => s.Roster.NameOf(e) == "Ashen Acolyte"), "no second Acolyte");
            Assert.GreaterOrEqual(p.Block, 10, "else Guard 10 (Balance report 6); the Acolyte may add GuardAll");
        }

        [Test]
        public void HelpersDontKeepTheFightGoing()
        {
            var s = Fight();
            var mother = s.Roster.Spawn(s, Def("ef.dreadnought_mother"));
            Assert.AreEqual(2, s.Roster.Minions.Count);
            Assert.AreEqual(20, mother.GetStatus("Plating"));
            s.StartPlayerTurn();
            TestKit.Play(s, TestKit.Card("test.big", 0, "DealDamage 60"), mother);
            Assert.AreEqual(100 - 40, mother.Hp, "plating soaks 20 first");
            mother.LoseHp(mother.Hp);
            Assert.IsTrue(s.Won);
        }

        [Test]
        public void EncounterIdsColumnBuildsGroups()
        {
            var warnings = new List<string>();
            var groups = EncounterBook.FromSheet(Sheet, warnings);
            Assert.IsEmpty(warnings);
            var coven = groups.Single(g => g.Name == "Hedge Witch x2-3");
            Assert.AreEqual(("ea.hedge_witch", 2, 3), coven.Members.Single());
            var late = groups.Single(g => g.LateOnly);
            Assert.AreEqual("(late) Stormhound Alpha + Stormhound", late.Name);
            Assert.AreEqual("elite", groups.Single(g => g.Name == "Choir Precentor + Ashen Acolyte").Tier);
            Assert.AreEqual(8, groups.Count(g => g.Tier == "boss"));
        }

        [Test]
        public void DreadnoughtPlatesBreakAt13And7AndRepairSwarmIsPlainGuard()
        {
            var s = Fight();
            var m = s.Roster.Spawn(s, Def("ef.dreadnought_mother"));
            Assert.AreEqual(3, EnemyRoster.PlatesLeft(m.GetStatus("Plating")));
            s.StartPlayerTurn();
            TestKit.Play(s, TestKit.Card("test.hit", 0, "DealDamage 8"), m);
            Assert.AreEqual(1, s.Events.Count(e => e.Detail == "Plate breaks"));
            Assert.AreEqual(2, EnemyRoster.PlatesLeft(m.GetStatus("Plating")));
            ForceNext(s, m, "Repair Swarm: Each Drone gives 5 Guard to the Mother");
            s.EndPlayerTurn();
            Assert.AreEqual(10, m.Block, "2 Drones x 5 Guard");
            Assert.AreEqual(12, m.GetStatus("Plating"), "plating not restored");
        }

        [Test]
        public void WardenCountersTheThirdCardOfOneType()
        {
            var s = Fight();
            var w = s.Roster.Spawn(s, Def("mh.thousand_eyed_warden"));
            s.StartPlayerTurn();
            var hit = TestKit.Card("test.hit", 0, "DealDamage 5");
            for (int i = 0; i < 3; i++) TestKit.Play(s, hit, w);
            Assert.AreEqual(150 - 10, w.Hp);
            Assert.AreEqual(5, w.Block);
        }

        [Test]
        public void EverySheetEncounterRunsToTheEnd([Values(1UL, 2UL)] ulong seed)
        {
            var bolt = TestKit.Card("lyra.ember_bolt", 1, "DealDamage 6 Fire; AddPip Fire 1");
            var ward = TestKit.Card("lyra.tide_ward", 1, "GainGuard 5; AddPip Water 1", CardType.Skill);
            var groups = EncounterBook.FromSheet(Sheet);
            Assert.AreEqual(24, groups.Count);
            foreach (var g in groups)
            {
                var s = new CombatState(new Combatant("lyra", 70), new List<Combatant>(),
                    Enumerable.Range(0, 10).Select(i => TestKit.Instance(i < 5 ? bolt : ward)), new RunRandom(seed));
                s.Roster.AddToLibrary(Sheet);
                Assert.IsEmpty(EncounterBook.Spawn(s, g), g.Name);
                for (int turn = 0; turn < 60 && !s.IsOver; turn++)
                {
                    s.StartPlayerTurn();
                    foreach (var c in s.Deck.Hand.ToList())
                        if (!s.IsOver && !StatusCards.IsUnplayable(c) && c.CurrentCost(s) <= s.Energy)
                            s.PlayCard(c, s.LivingEnemies.OrderBy(x => s.Roster.Minions.Contains(x) ? 1 : 0).FirstOrDefault());
                    if (!s.IsOver) s.EndPlayerTurn();
                }
                Assert.IsTrue(s.IsOver, g.Name + " should end within 60 turns");
            }
        }
    }
}
