using System.Collections.Generic;
using UnityEngine;
using TTA.Effects;

namespace TTA.Cards
{
    public enum CardType { Attack, Skill, Power, Gun, Tech }   // Gun and Tech: Rook's mounted hardpoints
    public enum CardTarget { One, All, Random, Self }
    public enum CardRarity { Starter, Common, Uncommon, Rare, Legendary, Ultimate }

    /// <summary>
    /// One card as designed. Written by the Card CSV importer from the shared Google Sheet:
    /// edit the sheet, not this asset. Never changes at runtime (see CardInstance).
    /// </summary>
    [CreateAssetMenu(menuName = "Through the Ages/Card", fileName = "card")]
    public sealed class CardDefinition : ScriptableObject
    {
        [Tooltip("Namespaced id, e.g. lyra.ember_bolt")]
        public string Id;
        public string DisplayName;
        public string Hero;
        [Tooltip("A playstyle name, or 'bridge'")]
        public string Playstyle;
        public CardRarity Rarity;
        public int Cost;
        public CardType Type;
        public CardTarget Target;
        public List<string> Keywords = new List<string>();
        [TextArea] public string Text;
        [Tooltip("The sheet's effects text, kept so the importer can show what it parsed")]
        [TextArea] public string EffectsSource;
        [SerializeReference] public List<EffectStep> Effects = new List<EffectStep>();
        public List<string> Tags = new List<string>();
        [Tooltip("Copies in the starting deck (0 = not a starter card)")]
        public int StarterCopies;
        [Tooltip("Audio's sound family: Strike, Volley, Wave, Ward, Hex, Channel, Power, Finisher")]
        public string SoundVerb;
        public string Status;
        [TextArea] public string Notes;

        public bool IsStarter => StarterCopies > 0;
        public bool IsFullArt => Rarity == CardRarity.Legendary;
        public bool Exhaust => Keywords.Contains("Exhaust");
        public bool HasTag(string tag) => Tags.Contains(tag.ToLowerInvariant());
    }
}
