# Lyra alpha audio pack (Audio dept, Riko)

Placeholder audio for the Lyra alpha build, made for this project with a small procedural synth (src/). Everything here is original and generated, so there are no licence strings. It is free to use and change, and you can regenerate it with `python3 src/gen_sfx.py <out>` and `python3 src/gen_music.py <out>`, which need numpy and scipy.

- sfx/card_<verb>_<element>.ogg: there are 8 verbs (strike, volley, wave, ward, hex, channel, power, finisher) and 5 elements (fire, water, earth, lightning, prism). card_<verb>.ogg is the fallback. Timing follows Art's spell VFX (impact times are in manifest.json).
- sfx/reaction_*.ogg: steam, magma, thunderfire, mire, stormwater, shatter. These are louder than card plays.
- sfx/hit_light|heavy|massive, enemy_attack, guard_gain, enemy_death
- sfx/pip_gain_1..4 (rising pitch), pip_gain (= 1), pip_fade
- sfx/ui_draw, ui_hover, ui_play_fail, ui_end_turn, ui_shuffle
- sfx/victory, sfx/defeat stingers
- music/elemental_battle_loop.ogg (112 BPM, D minor, 16 bars, seamless), music/elemental_boss_loop.ogg (Drowned Titan, 96 BPM, with the Hollowing drone), music/reward_loop.ogg (calm harp, 80 BPM)
- sfx_demo_reel.ogg: every alpha sound in one file, for listening through. The order is card verbs (strike, volley, wave, ward, hex, channel, finisher) × (fire, water, earth, lightning, prism), then reactions, hits, combat, pips, UI and stingers.

These are placeholders. The plan is to swap in or layer free CC0 packs and free AI music once the person gives feedback on the direction.
