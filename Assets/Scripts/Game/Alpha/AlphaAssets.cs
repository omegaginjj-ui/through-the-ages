using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace TTA.Game.Alpha
{
    /// <summary>
    /// Art for the alpha, loaded by file name from Assets/Resources/Alpha/Art (Kaede's layout).
    /// A missing file returns null and the screen draws a placeholder, so art can be swapped by dropping in a file.
    /// </summary>
    public static class AlphaArt
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        static Texture2D white, circle;

        public static Texture2D Get(string path)
        {
            if (cache.TryGetValue(path, out var t)) return t;
            t = Resources.Load<Texture2D>("Alpha/Art/" + path);
            if (t != null && IsPixel(path)) { t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp; }
            cache[path] = t;
            return t;
        }

        /// <summary>Pixel art (person's style switch 2026-12-19): sprites/ and portraits/ are point-filtered, never smoothed.</summary>
        public static bool IsPixel(string path) => path.StartsWith("sprites/") || path.StartsWith("portraits/") || path.StartsWith("pixel/");

        /// <summary>Kaede's battle sprite strip: sprites/&lt;id&gt;_&lt;anim&gt;.png, square frames laid out left to right.</summary>
        public static Texture2D Strip(string id, string anim) => Get("sprites/" + Short(id) + "_" + anim);
        public static Texture2D Portrait(string id) => Get("portraits/" + Short(id));

        /// <summary>Default playback speed per animation (frames per second).</summary>
        /// <summary>Character height inside sprite frames, by tier (Kaede: heroes and normals 64, elites 96, bosses 128).</summary>
        public static int CharSize(string tier) => tier == "boss" ? 128 : tier == "elite" ? 96 : 64;

        public static float Fps(string anim) => anim == "idle" ? 6f : anim == "walk" ? 8f : 12f;

        /// <summary>
        /// Draws one frame of a strip at a whole-number scale, feet on the bottom of the box and centred, so pixels stay square.
        /// time is seconds since the animation started; loop=false holds the last frame. flip mirrors it (enemies face left).
        /// </summary>
        /// charSize is the character's height inside the frame (PixelLab pads frames, e.g. a 64 px Lyra in 88 px frames): the scale fits the
        /// character, not the padded frame, to the box. 0 = use the frame size.
        public static void DrawStrip(Rect box, Texture2D strip, float time, float fps, bool loop = true, bool flip = false, int charSize = 0)
        {
            int frameSize = Mathf.Max(1, strip.height);
            int frames = Mathf.Max(1, strip.width / frameSize);
            int f = (int)(time * fps);
            f = loop ? f % frames : System.Math.Min(f, frames - 1);
            int fit = charSize > 0 ? System.Math.Min(charSize, frameSize) : frameSize;
            int scale = Mathf.Max(1, (int)Mathf.Min(box.width / fit, box.height / fit));
            float size = frameSize * scale;
            var r = new Rect(Mathf.Round(box.center.x - size / 2), Mathf.Round(box.yMax - size), size, size);
            float u = 1f / frames;
            GUI.DrawTextureWithTexCoords(r, strip, flip ? new Rect((f + 1) * u, 0, -u, 1) : new Rect(f * u, 0, u, 1));
        }

        /// <summary>How long a one-shot strip (attack, cast) runs.</summary>
        public static float Duration(Texture2D strip, string anim) => strip == null ? 0f : Mathf.Max(1, strip.width / Mathf.Max(1, strip.height)) / Fps(anim);

        public static Texture2D Card(string cardId) => Get("cards/" + Short(cardId));
        public static Texture2D Enemy(string enemyId) => Get("enemies/" + enemyId);
        public static Texture2D Frame(string tier) => Get("frames/frame_" + tier);
        public static Texture2D Vfx(string name) => Get("vfx/" + name);
        static string Short(string id) { int dot = id.IndexOf('.'); return dot >= 0 ? id.Substring(dot + 1) : id; }

        public static Texture2D White
        {
            get
            {
                if (white != null) return white;
                white = new Texture2D(2, 2);
                for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) white.SetPixel(x, y, Color.white);
                white.Apply();
                return white;
            }
        }

        /// <summary>A soft white disc, tinted for pips, energy and placeholder impacts.</summary>
        public static Texture2D Circle
        {
            get
            {
                if (circle != null) return circle;
                const int n = 64;
                circle = new Texture2D(n, n);
                for (int x = 0; x < n; x++)
                    for (int y = 0; y < n; y++)
                    {
                        float dx = (x - n / 2f + 0.5f) / (n / 2f), dy = (y - n / 2f + 0.5f) / (n / 2f);
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        circle.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1 - d) * 12f)));
                    }
                circle.Apply();
                return circle;
            }
        }
    }

    /// <summary>
    /// Sounds and music for the alpha, loaded by name from Assets/Resources/Alpha/Audio (Riko's layout), with
    /// volumes and impact times read from Riko's manifest.json. Missing files are silent.
    /// </summary>
    public sealed class AlphaAudio
    {
        readonly AudioSource sfx, riser;                          // riser: scheduled one-shot that leads into a synced switch
        readonly AudioSource[] decks = new AudioSource[2];       // two music players so tracks can crossfade
        int live;                                                 // index of the deck that is (or will be) audible
        AudioSource music => decks[live];
        readonly Dictionary<string, float> bpm = new Dictionary<string, float>();
        readonly Dictionary<string, float> length = new Dictionary<string, float>();
        double liveStartDsp, switchAt = -1;
        float liveVolume, oldVolume;
        const float Crossfade = 0.5f;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> volume = new Dictionary<string, float>();
        readonly Dictionary<string, float> impact = new Dictionary<string, float>();
        string playingMusic;
        public float MasterSfx = 1f, MasterMusic = 0.6f;

        public AlphaAudio(GameObject host)
        {
            sfx = host.AddComponent<AudioSource>();
            riser = host.AddComponent<AudioSource>();
            for (int i = 0; i < 2; i++) { decks[i] = host.AddComponent<AudioSource>(); decks[i].loop = true; }
            var manifest = Resources.Load<TextAsset>("Alpha/Audio/manifest");
            if (manifest != null) ReadManifest(manifest.text);
        }

        void ReadManifest(string json)
        {
            // "sfx/card_strike_fire.ogg": { "volume": 0.8, "length": 0.45, "impact": 0.25 }  (impact may be a list: first hit)
            foreach (Match m in Regex.Matches(json, "\"([a-z]+/[A-Za-z0-9_]+)\\.(?:ogg|wav)\"\\s*:\\s*\\{([^}]*)\\}"))
            {
                var key = m.Groups[1].Value;
                var body = m.Groups[2].Value;
                var v = Regex.Match(body, "\"volume\"\\s*:\\s*([0-9.]+)");
                if (v.Success) volume[key] = float.Parse(v.Groups[1].Value, CultureInfo.InvariantCulture);
                var i = Regex.Match(body, "\"impact\"\\s*:\\s*\\[?\\s*([0-9.]+)");
                if (i.Success) impact[key] = float.Parse(i.Groups[1].Value, CultureInfo.InvariantCulture);
                var b = Regex.Match(body, "\"bpm\"\\s*:\\s*([0-9.]+)");
                if (b.Success) bpm[key] = float.Parse(b.Groups[1].Value, CultureInfo.InvariantCulture);
                var len = Regex.Match(body, "\"length\"\\s*:\\s*([0-9.]+)");
                if (len.Success) length[key] = float.Parse(len.Groups[1].Value, CultureInfo.InvariantCulture);
            }
        }

        AudioClip Clip(string key)
        {
            if (clips.TryGetValue(key, out var c)) return c;
            c = Resources.Load<AudioClip>("Alpha/Audio/" + key);
            clips[key] = c;
            return c;
        }

        /// <summary>Plays the first of the names that exists (e.g. "card_strike_fire", "card_strike"). Returns the impact time.</summary>
        public float Sfx(params string[] names)
        {
            foreach (var n in names)
            {
                var key = "sfx/" + n;
                var c = Clip(key);
                if (c == null) continue;
                sfx.PlayOneShot(c, (volume.TryGetValue(key, out var v) ? v : 0.8f) * MasterSfx);
                return impact.TryGetValue(key, out var t) ? t : 0f;
            }
            return 0f;
        }

        /// <summary>
        /// Switches music. Tracks on a shared beat grid (Riko: the map loop is exactly half the battle tempo) change on the
        /// next shared bar line with a 0.5 s crossfade, so the beat never stumbles; other tracks crossfade right away.
        /// Plays the first name whose file exists.
        /// </summary>
        public void Music(params string[] names)
        {
            string key = null; AudioClip c = null;
            foreach (var n in names) { c = Clip("music/" + n); if (c != null) { key = "music/" + n; break; } }
            if (key == null) { if (names.Length > 0 && playingMusic != names[0]) StopMusic(); return; }
            if (playingMusic == key) return;

            double now = AudioSettings.dspTime, at = now + 0.05;
            var old = decks[live];
            if (old.isPlaying && playingMusic != null && bpm.TryGetValue(playingMusic, out var b0) && bpm.TryGetValue(key, out var b1))
            {
                float hi = Mathf.Max(b0, b1), lo = Mathf.Min(b0, b1), ratio = hi / lo;
                if (Mathf.Abs(ratio - Mathf.Round(ratio)) < 0.01f && ratio <= 4.01f)
                {
                    double bar = 4 * 60.0 / lo;                    // the slower track's bar (map: 2.857 s) is on both grids
                    double since = now - liveStartDsp;
                    at = liveStartDsp + System.Math.Ceiling((since + 0.1) / bar) * bar;
                    // Map -> battle: Riko's riser fills the last map bar and ends on the downbeat (waits one more bar if needed).
                    const string RiserKey = "sfx/music_riser_map_to_battle";
                    var rc = playingMusic.Contains("map") && key.Contains("battle") ? Clip(RiserKey) : null;
                    if (rc != null)
                    {
                        double rl = length.TryGetValue(RiserKey, out var l) ? l : rc.length;
                        while (at - rl < now + 0.05) at += bar;
                        riser.clip = rc;
                        riser.volume = (volume.TryGetValue(RiserKey, out var rv) ? rv : 0.7f) * MasterSfx;
                        riser.PlayScheduled(at - rl);
                    }
                }
            }
            playingMusic = key;
            oldVolume = old.isPlaying ? old.volume : 0f;
            live = 1 - live;
            var next = decks[live];
            next.Stop();
            next.clip = c;
            liveVolume = (volume.TryGetValue(key, out var v) ? v : 0.7f) * MasterMusic;
            next.volume = 0f;
            next.PlayScheduled(at);
            liveStartDsp = at;
            switchAt = at;
        }

        /// <summary>Call every frame: runs the crossfade around the switch point.</summary>
        public void Tick()
        {
            if (switchAt < 0) return;
            float t = Mathf.Clamp01((float)((AudioSettings.dspTime - (switchAt - Crossfade / 2)) / Crossfade));
            decks[live].volume = liveVolume * t;
            decks[1 - live].volume = oldVolume * (1 - t);
            if (t >= 1f) { decks[1 - live].Stop(); switchAt = -1; }
        }

        public void StopMusic() { playingMusic = null; switchAt = -1; riser.Stop(); foreach (var d in decks) d.Stop(); }
    }
}
