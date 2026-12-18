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
            cache[path] = t;
            return t;
        }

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
        readonly AudioSource sfx, music;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> volume = new Dictionary<string, float>();
        readonly Dictionary<string, float> impact = new Dictionary<string, float>();
        string playingMusic;
        public float MasterSfx = 1f, MasterMusic = 0.6f;

        public AlphaAudio(GameObject host)
        {
            sfx = host.AddComponent<AudioSource>();
            music = host.AddComponent<AudioSource>();
            music.loop = true;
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

        public void Music(string name)
        {
            if (playingMusic == name) return;
            playingMusic = name;
            var key = "music/" + name;
            var c = Clip(key);
            music.Stop();
            if (c == null) return;
            music.clip = c;
            music.volume = (volume.TryGetValue(key, out var v) ? v : 0.7f) * MasterMusic;
            music.Play();
        }

        public void StopMusic() { playingMusic = null; music.Stop(); }
    }
}
