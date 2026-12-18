# Alpha VFX flipbooks (Kaede / Art)
Each file is a horizontal strip of 8 frames at 256x256 (2048x256 total), transparent PNG, centred on the target.
Play at 12 fps (about 0.65 s). The impact frame is the one where damage numbers and the hit sound go.

| file | impact frame (0-based) | note |
|---|---|---|
| fire_strike.png | 2 | burst grows, then fades |
| water_strike.png | 1 | splash ring |
| earth_strike.png | 1 | shards plus a dust ring; anchor slightly low |
| lightning_strike.png | 2 | bolt from above, flash on frames 2-3 |
| guard.png | 3 | hex shield on the caster; fades out |

These line up with Riko's 8 verb groups. For the alpha, every Strike/Volley/Wave/Hex card uses its element's strike, and Ward cards use guard.
