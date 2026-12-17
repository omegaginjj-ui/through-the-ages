namespace TTA.Combat
{
    public enum CombatEventKind { CardPlayed, Damage, Block, Status, Draw, Energy, Heal, Death, Reaction, Intent, Hack, Snap, HpLoss, Mount, GunFire, Shade, Ascend, Trial, Telegraph, TurnStart, TurnEnd }

    /// <summary>
    /// What happened, in order. The rules resolve instantly; the view replays this log
    /// to play animations, VFX tags and sounds at whatever speed it likes.
    /// </summary>
    public readonly struct CombatEvent
    {
        public readonly CombatEventKind Kind;
        public readonly string Source;
        public readonly string Target;
        public readonly string Detail;
        public readonly int Amount;

        public CombatEvent(CombatEventKind kind, string source, string target, int amount, string detail = null)
        {
            Kind = kind; Source = source; Target = target; Amount = amount; Detail = detail;
        }

        public override string ToString() => $"{Kind} {Source}->{Target} {Amount} {Detail}".Trim();
    }
}
