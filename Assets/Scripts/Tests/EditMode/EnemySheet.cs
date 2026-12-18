using System.Collections.Generic;
using TTA.Enemies;
using UnityEngine;

namespace TTA.Tests
{
    /// <summary>Snapshot of the sheet's Enemies tab (2026-12-18, after Balance report 6) so tests run offline. Re-copy when the sheet changes a lot.</summary>
    public static class EnemySheet
    {
        public static EnemyDefinition D(string id, string name, string era, string tier, string hp, string pattern, string intents, string passives, string encounterIds = "")
        {
            var d = ScriptableObject.CreateInstance<EnemyDefinition>();
            d.Id = id; d.DisplayName = name; d.Era = era; d.Tier = tier; d.HpText = hp; d.PatternText = pattern; d.IntentsText = intents; d.Passives = passives; d.EncounterIds = encounterIds;
            d.Warnings = d.ParseFromText();
            return d;
        }

        public static List<EnemyDefinition> All() => new List<EnemyDefinition>
        {
            D("ea.hedge_witch", "Hedge Witch", "Elemental Age", "normal", "20-22", "cycle, random start", "Drench Hex: Sapped 1 + Attack 3 | Thornlash: Attack 7 | Hedge Ward: GuardAll 5", "", "ea.hedge_witch x2-3"),
            D("ea.stormhound", "Stormhound", "Elemental Age", "normal", "12-14", "cycle, random start", "Snap: Attack 3x2 | Lunge: Attack 6 | Howl: StrengthAll 1", "Pack: acts before other enemies.", "ea.stormhound x3"),
            D("ea.stormhound_alpha", "Stormhound Alpha", "Elemental Age", "normal", "44-48", "cycle", "Maul: Attack 11 | Snap: Attack 6x2 | Howl: Strength 2 | Thunder Pounce: Attack 14", "", "ea.stormhound_alpha / late: ea.stormhound_alpha; ea.stormhound"),
            D("ea.watchfire_zealot", "Watchfire Zealot", "Elemental Age", "normal", "26-28", "cycle, random start", "Brand: Attack 6 + AddCard Ash 1 discard | Fan the Watchfire: Strength 2 | Torch Swing: Attack 10", "", "ea.watchfire_zealot; ea.hedge_witch / ea.watchfire_zealot x2"),
            D("ea.saltmere_wrecker", "Saltmere Wrecker", "Elemental Age", "normal", "30-32", "cycle", "Gaff Hook: Attack 8 | Cast Net: Rooted 1 + Guard 6 | Heave: Attack 5x2", "", "ea.saltmere_wrecker; ea.stormhound / ea.saltmere_wrecker x2"),
            D("ea.barrow_delver", "Barrow Delver", "Elemental Age", "normal", "34-36", "cycle", "Dig In: Guard 10 | Pick Swing: Attack 9 | Cave-in: Attack 4 + Exposed 1", "Stoneskin: starts each fight with 6 Guard.", "ea.barrow_delver; ea.hedge_witch"),
            D("ea.ashen_acolyte", "Ashen Acolyte", "Elemental Age", "normal", "24-26", "cycle, random start", "Ink Chant: StrengthAll 1 + AddCard Ink 1 draw | Cinder Palm: Attack 7 | Hollow Hymn: Attack 5 + GuardAll 4", "", "ea.ashen_acolyte x2; ea.hollow_brine"),
            D("ea.hollow_brine", "Hollow Brine", "Elemental Age", "normal", "34-38", "cycle", "Grasp: Attack 7 + AddCard Brine 1 discard | Drag Under: Attack 12 | Rise: Guard 8", "Resurface: the first time it dies, it returns at the start of the next enemy turn with 12 HP (once).", "ea.hollow_brine x2"),
            D("ea.inkbound_hound", "Inkbound Hound", "Elemental Age", "normal", "18-20", "cycle, random start", "Rend: Attack 4x2 | Ink Bite: Attack 5 + Sapped 1 | Howl: StrengthAll 1", "Pack: acts before other enemies.", "ea.inkbound_hound x3"),
            D("ea.inkwitch", "Inkwitch", "Elemental Age", "normal", "28-30", "cycle", "Word of Silence: Sapped 2 + Exposed 1 | Ink Lash: Attack 10 | Mend in Ink: HealAll 5", "", "ea.inkwitch; ea.ashen_acolyte"),
            D("ea.rune_warden", "Rune-warden", "Elemental Age", "elite", "86-90", "cycle", "Rune Hammer: Attack 15 | Inscribe: Strength 3 + Guard 12 | Twin Strike: Attack 7x2 | Landfall: Attack 20", "Rebuke: whenever one hit deals 12 or more to it, it gains 6 Guard and deals 4 back.", "ea.rune_warden"),
            D("ea.choir_precentor", "Choir Precentor", "Elemental Age", "elite", "56-60", "cycle", "Lead the Hymn: Summon Ashen Acolyte (only if no Acolyte alive; else Guard 10) | Ashen Verse: Attack 8x2 | Silence: Sapped 2 + Attack 6 | Crescendo: Attack 18", "Conductor: while it has an Acolyte alive, it takes 15% less damage.", "ea.choir_precentor; ea.ashen_acolyte"),
            D("ea.bell_wraith", "Bell Wraith", "Elemental Age", "elite", "78-82", "cycle", "Toll: Exposed 2 + Attack 6 | Drowned Peal: Attack 4x4 | Undertow: Attack 10 + AddCard Brine 2 discard | Toll of the Deep: Attack 18", "Echo: every 3rd card you play each turn, it gains 5 Guard.", "ea.bell_wraith"),
            D("ea.ashen_choir", "The Ashen Choir", "Elemental Age", "boss", "3 voices x 36 (108)", "each voice cycles; shared Verse counter", "Alto: Attack 5x2 / Sapped 1 + Attack 5 | Tenor: Attack 10 / GuardAll 6 | Bass: StrengthAll 1 / Attack 12 | Crescendo (all voices, when Verses reach 10): Attack 24 + AddCard Ash 2 discard; Verses reset", "One Voice: each enemy turn the Choir gains 1 Verse per living voice. Killing a voice slows the Crescendo. Discord: whenever one hit deals 12 or more to a voice, the Choir loses 2 Verses. Falter: when a voice falls, the other voices lose their next action (a shown Crescendo is delayed one action, not cancelled; Verses reset only when it fires). The last voice left gains Strength 3.", "ea.ashen_choir"),
            D("ea.drowned_titan", "The Drowned Titan", "Elemental Age", "boss", "130", "cycle; phase 2 at half HP", "Chain Swing: Attack 13 | Undertow: Attack 8 + AddCard Brine 2 discard | Brace in the Deep: Guard 20 | Telegraph 1: Tidal Slam: Attack 24 (warned a turn early) | Phase 2: The Chains Break: Strength 2, then cycle adds Flood: Rooted 1 + Attack 10", "Rising Tide: every 3rd enemy turn it gains Strength 1 and shuffles 1 Brine into your draw pile.", "ea.drowned_titan"),
            D("ns.the_static", "The Static", "Neon Sprawl", "boss", "120", "cycle", "Corrupt: Attack 8 + Erase 1 | Feedback Loop: Attack 5x3 | Defrag: Guard 15 + Strength 2 | Telegraph 1: Memory Wipe: Erase 2 + Attack 20", "Erase N: removes N random cards from your draw pile for this fight (they come back after). Each 4 cards Erased, The Static gains Strength 1.", "ns.the_static"),
            D("ns.sable", "Sable", "Neon Sprawl", "boss", "85", "cycle", "Trace: Exposed 2 + Attack 6 | ICE Spike: Attack 14 | Purge: remove all your Guard + Attack 8 | Lockdown: Guard 18 + Rooted 1", "Countermeasures: whenever you play a power, Sable gains 6 Guard and 1 Strength.", "ns.sable"),
            D("mh.thousand_eyed_warden", "The Thousand-Eyed Warden", "Mythic Heavens", "boss", "150", "cycle", "Gaze: Exposed 1 + Attack 8 | Gate Strike: Attack 16 | All-Seeing: Guard 14 | Judgement: Attack 6x3", "Foresight: the third card of the same type (attack/skill/power) you play in a turn is Countered: it does nothing and the Warden gains 5 Guard.", "mh.thousand_eyed_warden"),
            D("mh.chained_titan", "The Chained Titan", "Mythic Heavens", "boss", "240 + 4 chains x 20", "cycle; strength grows as chains break", "Strain: Attack 10 | Quake: Attack 6 + Rooted 1 | Mountain Fist: Attack 18 | Roar: Strength 2", "Bound: each living chain cuts its damage by 20%. The Hollowing eats 1 chain at the end of every 3rd enemy turn. You can attack chains (20 HP each), but breaking them frees it faster.", "mh.chained_titan"),
            D("ef.dreadnought_mother", "Dreadnought Mother", "Exo Frontier", "boss", "100 + armour plating 20", "cycle", "Launch Bay: Summon 1 Drone | Broadside: Attack 7x2 | Repair Swarm: Each Drone gives 5 Guard to the Mother | Telegraph 1: Main Gun: Attack 23", "Armour Plates: 20 plating that never fades, shown as 3 plates (break at 13, 7 and 0); damage hits plating first. Drones: 12 HP, Attack 4 each turn, max 3.", "ef.dreadnought_mother"),
            D("ef.admiral_kessick", "Admiral Vey Kessick", "Exo Frontier", "boss", "90", "cycle", "Sidearm: Attack 9 | Rally the Fleet: StrengthAll 1 + Summon Escort (if none) | Tactical Shield: Guard 16 | Telegraph 2: Orbital Strike: Attack 25 (target marked 2 turns early; warning cue)", "Command: while an Escort lives, Kessick takes 20% less damage. Escort: 20 HP, Attack 8, Guard 6 alternating.", "ef.admiral_kessick"),
        };
    }
}
