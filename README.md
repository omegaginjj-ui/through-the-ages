# Through the Ages

Unity roguelike deckbuilder. Four heroes (Lyra, Glitch, Rook, Theo) dive through eras.

## Lyra alpha (play this first)

Open the project in Unity 6000.7.1f1 and the **Lyra alpha** scene opens by itself (or **Tools → Through the Ages → Open Lyra Alpha**). Press **Play**.
A branching map: 3 roads (Safe, Main, Hollow) x 15 floors with fights, elites, events, shops, hot springs and a treasure floor, then one of the Elemental Age's two bosses. Lyra has 18 cards in this build. Map rules come from the sheet's Map tab; events from `Assets/Resources/Alpha/Data/Events.csv` (Events tab). Relics are not in this build yet.

Swapping art, music and sounds: everything loads by file name from `Assets/Resources/Alpha/`.
- Art: `Art/map_elemental.png`, `Art/map/node_<fight|elite|event|shop|rest|treasure|boss>.png`, `Art/shop_elemental.png`, `Art/rest_elemental.png`, `Art/events/<event id>.png`, `Art/lyra_battle.png`, `Art/bg_elemental_battle.png`, `Art/bg_highspire_boss.png`, `Art/cards/<card>.png`, `Art/enemies/<enemy id>.png`, `Art/frames/frame_<tier>.png`, `Art/vfx/<element>_strike.png` (8-frame strips) and `Art/vfx/guard.png`.
- Audio: `Audio/music/*.ogg`, `Audio/sfx/card_<verb>_<element>.ogg` (falls back to `card_<verb>`), `reaction_<name>`, `hit_*`, `ui_*`, `victory`, `defeat`. Volumes come from `Audio/manifest.json`.
Replace a file with one of the same name and press Play again. A missing file just shows a drawn placeholder or plays nothing.
Art and Audio deliver to `/mnt/project-files/art/alpha-lyra/` and `/mnt/project-files/audio/alpha/`; `python3 Tools/sync_alpha_assets.py` copies them in.
Cards and enemies come from `Assets/Resources/Alpha/Data/*.csv` (a snapshot of the sheet tabs; replace with a fresh CSV download to update).

## Quick start (Unity 6000.7.1f1)

1. Clone the repo (GitHub Desktop: File → Clone repository → `through-the-ages`).
2. Unity Hub → **Add → Add project from disk** → pick the `through-the-ages` folder → open it with 6000.7.1f1. The first open takes a few minutes while Unity creates its project files.
3. In Unity: **Tools → Through the Ages → Quick Start (Lyra)**. It imports the bundled sheet snapshot (`Assets/SheetData`: Lyra's cards + all enemies) and opens the Lyra combat sandbox.
4. Press **Play**. Pick a fight along the top bar, click cards to play them, End turn to let enemies act.

If anything is red in the Console, copy the first error and send it to Engineering.

## Open the project
1. Install **Unity 6.7 LTS** with Unity Hub.
2. In Unity Hub: **Add → Add project from disk** and pick this folder. Unity creates `ProjectSettings/` and `Packages/` on first open; commit them. If Hub says the folder is not a project, create a new **Universal 2D** project with Unity 6.7 in this folder instead (keep the existing `Assets/Scripts`).
3. In Package Manager add: Universal RP (2D Renderer), 2D Animation, Input System, Addressables, Localization, Test Framework, Newtonsoft Json (`com.unity.nuget.newtonsoft-json`).

## Layout
- `Assets/Scripts/Core/Cards` — card data (`CardDefinition`), runtime `CardInstance`.
- `Assets/Scripts/Core/Effects` — effect steps a card is built from.
- `Assets/Scripts/Core/Combat` — the action queue every effect goes through.
- `Assets/Scripts/Core/Run` — seeded random streams.
- `Assets/Scripts/Editor` — the card sheet importer (Google Sheet → card assets).
- `Assets/Scripts/Tests/EditMode` — rules tests that run without a scene.

## Cards
Cards are written in the shared Google Sheet (one tab per hero). In Sheets use **File → Download → CSV** on a hero tab, then in Unity **Tools → Through the Ages → Import Card CSV...**. Cards land in `Assets/Content/Heroes/<Hero>/Cards/<id>.asset`. Re-importing updates them in place; cards removed or renamed in the sheet are listed in the Console so you can delete the old asset.

Enemies use the same menu: download the **Enemies** tab as CSV and import it. The importer spots the `intents` column and writes `Assets/Content/Enemies/<Era>/<id>.asset`. Fights come from the `encounter_ids` column (`a x2-3; b / late: c`); enemy passives are hand-coded in `Core/Combat/EnemyRoster.cs`, and the Console warns about any passive that isn't built yet.

The `effects` column is `Step args; Step args`. A prefix with a colon wraps the next step only: `Repeat 3: DealDamageRandom 4 Fire`, `IfStatus Burn: ApplyStatus Burn 2`, `OnTurnStart: AddPip Fire 1`. `ByHighestPip: Fire=... | Water=... | None=...` picks a branch. `A + B` runs two steps as one (inside `Repeat`, a random hit and its status land on the same enemy). Steps the code doesn't know yet are kept and warn in the Console when played. All 243 cards of the four heroes parse.

## Glitch
Quickhack queue (`HackQueue`: Instant fires now, Loop N each turn start, Charged next turn start; 3 slots, a full queue fires its oldest), cyberware (`InstallRack`: up to 4, the 5th replaces the oldest; `Install:` gives a card's bonuses and triggers to that piece), the Cyberpsycho meter (`PsychoMeter`: +5 per card, one roll at end of turn at meter - 50 percent, a snap puts the playstyle's ultimate into next turn's hand; enable it and fill `Ultimates` when Glitch is the hero), and Rage (adds to an attack's first hit, then the spent Rage goes).

## Rook
Power cells (`PowerCells`: +1 per turn, max 5, kept between turns), guns on hardpoints (`Hardpoints`: 2 slots, each gun fires at the end of your turn and uses 1 ammo, then goes to the discard pile; a 3rd replaces the oldest), and tech (`Tech Core|Legs:` wraps every step after it; a new tech replaces the old one in that slot). `Target=MostHP` at the end of a step aims it at the healthiest enemy.

## Theo
Divinity (`DivinityTrack`: starts at 3, +1 per turn, Ascends at 10 for 2 turns: attacks +3, +3 Guard per Guard gain, first card each turn costs 1 less; then resets), Shades (`ShadeHost`: up to 5, hit a random enemy at the end of your turn), and Trials (checked at the end of your turn).

Call `CombatState.SetupHero("glitch" | "rook" | "theo", ultimates)` before the first turn to switch on the hero's system.

## Reactions and enemies
Marks (Fire = Burn, Water = Soaked, Earth = Grounded, Lightning = Charged) come only from cards that apply them; a plain elemental hit leaves none. Hitting, or marking, an enemy that has a different mark triggers that pair's reaction (Steam, Magma, Thunderfire, Mire, Stormwater, Shatter) and uses the old mark up; Burn is halved instead. Reaction damage never reacts. Enemies act from an `EnemyBrain` move list (attack, block, buff, debuff) shown as their intent; Burn ticks at the end of the player's turn, before enemies act.

Cards never upgrade from plays (no mastery). Rarity: starter, common, uncommon, rare, legendary (full art), ultimate (Glitch). The `starter` column takes yes or a copy count (e.g. 4). `sound_verb` is Audio's sound family. Mutations fuse cards at runtime (`CardInstance.Mutate`).

## Play a test fight (greybox)
1. Import the hero's tab and the Enemies tab (see Cards above).
2. **Tools → Through the Ages → Open Lyra Combat Sandbox** (Glitch, Rook and Theo too). It builds `Assets/Scenes/CombatSandbox_<Hero>.unity` with the hero's starter deck and every imported enemy. Pick a fight and an act (1-3) along the top bar. Without the Enemies tab imported it falls back to placeholder enemies.
3. Press **Play**. Click a card; if it needs a target and there are several enemies, click **Target** under one. **End turn** runs the enemy turn. The top bar switches encounters and seeds.

The screen is a plain debug UI for testing rules; the enemies are placeholders until Game Design's enemy sheet exists.

## Audio (FMOD)
FMOD for Unity is a free download from fmod.com (needs a free FMOD account), so it isn't in the repo yet. Download the Unity integration package for FMOD Studio 2.03, import it via **Assets → Import Package → Custom Package**, and point it at Audio's FMOD project. Code only fires events and sets parameters; Audio owns which sounds play.

## Tests
**Window → General → Test Runner → EditMode → Run All.** The rules code is plain C#, so the tests run without a scene.

## Rules
- Content is data; logic is plain C# and never depends on scenes.
- Every random roll comes from a named seeded stream.
- Free assets only (CC0 / free packs). Record each asset's licence in `Docs/ASSETS.md`.
