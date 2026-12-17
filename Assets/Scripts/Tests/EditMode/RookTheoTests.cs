using System.Linq;
using NUnit.Framework;
using TTA.Cards;
using TTA.Combat;
using TTA.Effects;

namespace TTA.Tests
{
    public class RookTests
    {
        private static CombatState Ready(int enemies = 1)
        {
            var s = TestKit.Fight(9, enemies); s.Cells.Enabled = true; s.StartPlayerTurn(); s.Energy = 99;
            return s;
        }

        [Test]
        public void CellsGainEachTurnAndCap()
        {
            var s = Ready();
            Assert.AreEqual(1, s.Cells.Held);
            TestKit.Play(s, TestKit.Card("rook.reactor_surge", 1, "GainCells 9", CardType.Skill));
            Assert.AreEqual(5, s.Cells.Held);
        }

        [Test]
        public void GunFiresEachTurnUntilOutOfAmmo()
        {
            var s = Ready(); var e = s.Enemies[0];
            var gun = TestKit.Instance(TestKit.Card("rook.smg", 0, "Mount Ammo 2: DealDamage 3", CardType.Gun));
            s.Deck.Hand.Add(gun); s.PlayCard(gun, e);
            Assert.IsFalse(s.Deck.Discard.Contains(gun));
            for (int t = 0; t < 3; t++) { s.EndPlayerTurn(); s.StartPlayerTurn(); }
            Assert.AreEqual(44, e.Hp);
            Assert.AreEqual(0, s.Guns.Guns.Count);
            Assert.IsTrue(s.Deck.Discard.Contains(gun) || s.Deck.DrawPile.Contains(gun) || s.Deck.Hand.Contains(gun));
        }

        [Test]
        public void ThirdGunReplacesOldestAndGunKataFiresFree()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("rook.gun_kata", 1, "OnMount: FireThatGunFree", CardType.Power));
            for (int i = 0; i < 3; i++) TestKit.Play(s, TestKit.Card("g" + i, 0, "Mount Ammo 2: DealDamage 2", CardType.Gun));
            Assert.AreEqual(2, s.Guns.Guns.Count);
            Assert.AreEqual(44, e.Hp);
            Assert.IsTrue(s.Guns.Guns.All(g => g.Ammo == 2));
        }

        [Test]
        public void FieldMountTokenAndBurstFirePerGun()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("rook.field_mount", 1, "MountToken Autogun Ammo 3: DealDamageRandom 3", CardType.Skill));
            TestKit.Play(s, TestKit.Card("rook.burst_fire", 1, "Repeat 3+Guns: DealDamage 3"));
            Assert.AreEqual(38, e.Hp);
        }

        [Test]
        public void TechWrapsEveryStepAndReplacesSlot()
        {
            var r = EffectParser.Parse("Tech Core: OnTurnStart: GainGuard 6; OnHit: GainCells 1");
            Assert.AreEqual(1, r.Steps.Count);
            Assert.AreEqual(2, ((Tech)r.Steps[0]).Steps.Count);
            var s = Ready();
            TestKit.Play(s, TestKit.Card("rook.big_sister", 3, "Tech Core: OnTurnStart: GainGuard 6; OnHit: GainCells 1", CardType.Tech));
            TestKit.Play(s, TestKit.Card("rook.fusion_core", 2, "Tech Core: CellsPerTurn 2", CardType.Tech));
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(0, s.Player.Block, "Big Sister was replaced");
            Assert.AreEqual(3, s.Cells.Held);
        }

        [Test]
        public void OrbitalUplinkSpendsCellsForCost()
        {
            var s = Ready();
            s.Cells.Gain(s, 2);
            var c = TestKit.Instance(TestKit.Card("rook.orbital_uplink", 3, "SpendCellsForCost 3; DealDamage 30"));
            Assert.AreEqual(0, c.CurrentCost(s));
            s.Deck.Hand.Add(c); s.PlayCard(c, s.Enemies[0]);
            Assert.AreEqual(0, s.Cells.Held);
        }

        [Test]
        public void SpotterAndTargetLockBoostNextHit()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("rook.spotter_drone", 1, "ApplyStatus Targeted 4", CardType.Skill));
            TestKit.Play(s, TestKit.Card("rook.target_lock", 0, "SpendCells 1; ApplyStatus DoubleNextHit 1", CardType.Skill));
            TestKit.Play(s, TestKit.Card("hit", 1, "DealDamage 6"));
            Assert.AreEqual(30, e.Hp);   // (6 + 4) x 2
        }

        [Test]
        public void MostHpTargetingAndPierce()
        {
            var s = Ready(2);
            s.Enemies[1].Heal(0); s.Enemies[0].TakeDamage(10);
            s.Enemies[1].GainBlock(10);
            TestKit.Play(s, TestKit.Card("rook.railgun", 2, "Mount Ammo 2: DealDamagePierce 10 Target=MostHP", CardType.Gun), s.Enemies[0]);
            s.EndPlayerTurn();
            Assert.AreEqual(40, s.Enemies[1].Hp);
        }
    }

    public class TheoTests
    {
        private static CombatState Ready(int enemies = 1)
        {
            var s = TestKit.Fight(13, enemies); s.Divinity.Enable(); s.StartPlayerTurn(); s.Energy = 99;
            return s;
        }

        [Test]
        public void FightStartsAtThreePlusOne()
        {
            var s = Ready();
            Assert.AreEqual(4, s.Divinity.Value);
        }

        [Test]
        public void AscendAtTenForTwoTurnsThenReset()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("theo.underworld_toll", 1, "GainDivinity 6", CardType.Skill));
            Assert.IsTrue(s.Divinity.Ascended);
            TestKit.Play(s, TestKit.Card("theo.spear_thrust", 1, "DealDamage 6"));
            Assert.AreEqual(41, e.Hp);
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.IsTrue(s.Divinity.Ascended);
            s.EndPlayerTurn();
            Assert.IsFalse(s.Divinity.Ascended);
            Assert.AreEqual(0, s.Divinity.Value);
        }

        [Test]
        public void ShadesStrikeAtTurnEndAndFade()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("theo.shade_summon", 1, "SummonShade 3 2", CardType.Skill));
            TestKit.Play(s, TestKit.Card("theo.shadow_legion", 1, "ShadeBonus 2", CardType.Power));
            for (int t = 0; t < 3; t++) { s.EndPlayerTurn(); s.StartPlayerTurn(); }
            Assert.AreEqual(40, e.Hp);
            Assert.AreEqual(0, s.Shades.Shades.Count);
        }

        [Test]
        public void TrialPaysOutWhenMet()
        {
            var s = Ready();
            TestKit.Play(s, TestKit.Card("theo.trial_accepted", 1, "GainGuard 5; TrialDamageThisTurn 15: GainDivinity 3", CardType.Skill));
            TestKit.Play(s, TestKit.Card("big", 1, "DealDamage 15"));
            s.EndPlayerTurn();
            Assert.AreEqual(7, s.Divinity.Value);
        }

        [Test]
        public void OnKillOnlyCountsThisCard()
        {
            var s = Ready(2);
            s.Enemies[0].TakeDamage(48);
            TestKit.Play(s, TestKit.Card("theo.windcutter", 0, "DealDamage 3; OnKill: Draw 1"), s.Enemies[0]);
            int hand = s.Deck.Hand.Count;
            TestKit.Play(s, TestKit.Card("theo.windcutter", 0, "DealDamage 3; OnKill: Draw 1"), s.Enemies[1]);
            Assert.AreEqual(hand, s.Deck.Hand.Count);
        }

        [Test]
        public void CheatDeathSavesOnce()
        {
            var s = Ready();
            TestKit.Play(s, TestKit.Card("theo.cheat_death", 2, "OnceDeathSave 10", CardType.Power));
            s.PlayerLoseHp(100);
            Assert.AreEqual(10, s.Player.Hp);
            s.PlayerLoseHp(100);
            Assert.IsTrue(s.Player.IsDead);
        }

        [Test]
        public void UnhurtThisTurnPaysNextTurn()
        {
            var s = Ready();
            TestKit.Play(s, TestKit.Card("theo.sunforged_aegis", 1, "GainGuard 8; IfUnhurtThisTurn: GainDivinityNextTurn 2", CardType.Skill));
            s.EndPlayerTurn(); s.StartPlayerTurn();
            Assert.AreEqual(7, s.Divinity.Value);   // 4 + 1 + 2
        }

        [Test]
        public void UnconqueredSunNeedsFiveDivinity()
        {
            var s = Ready(); var e = s.Enemies[0];
            TestKit.Play(s, TestKit.Card("theo.unconquered_sun", 2, "WhileDivinity 5: AttackBonus 3", CardType.Power));
            TestKit.Play(s, TestKit.Card("hit", 1, "DealDamage 5"));
            Assert.AreEqual(45, e.Hp);
            s.Divinity.Gain(s, 1);
            TestKit.Play(s, TestKit.Card("hit", 1, "DealDamage 5"));
            Assert.AreEqual(37, e.Hp);
        }
    }
}
