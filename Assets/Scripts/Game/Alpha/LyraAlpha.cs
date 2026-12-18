using System.Collections.Generic;
using System.Linq;
using TTA.Cards;
using TTA.Combat;
using UnityEngine;

namespace TTA.Game.Alpha
{
    /// <summary>
    /// The Lyra alpha: title, path, fights, card rewards, rest, boss. Drawn with IMGUI on a 1920x1080 canvas
    /// scaled to the window, so it needs no prefabs, fonts or UI setup. Art and sound load by file name
    /// (AlphaArt / AlphaAudio); anything missing gets a drawn placeholder or silence.
    /// </summary>
    public sealed class LyraAlpha : MonoBehaviour
    {
        const float W = 1920, H = 1080;
        public ulong Seed = 1;

        enum Screen { Title, Path, Fight, Reward, Rest, End }
        Screen screen = Screen.Title;
        AlphaRun run;
        AlphaAudio sound;
        string loadError;

        // Fight view state
        CombatState S => run?.Combat;
        CardInstance selected;
        int hovered = -1, lastHovered = -1;
        int seen;
        float busyUntil;                    // events still playing out (blocks End turn)
        float nextEventAt;
        readonly Queue<CombatEvent> pending = new Queue<CombatEvent>();
        readonly Dictionary<string, float> shownHp = new Dictionary<string, float>();
        readonly Dictionary<string, float> lunge = new Dictionary<string, float>();
        readonly Dictionary<string, float> flash = new Dictionary<string, float>();
        readonly Dictionary<string, Rect> enemyRects = new Dictionary<string, Rect>();
        readonly List<Floater> floaters = new List<Floater>();
        readonly List<Fx> fxs = new List<Fx>();
        float shake;
        string banner; float bannerAt;
        bool showDeck;
        string lastCardElement = "prism";
        string lastCardVerb = "strike";

        struct Floater { public string Text; public Vector2 Pos; public Color Color; public float At; public float Size; }
        struct Fx { public Texture2D Tex; public Color Tint; public Vector2 Pos; public float At; public float Size; public bool Low; }

        GUIStyle label, big, title, small, cardName, cardText, button, centered;

        // ---------- lifecycle ----------

        void Start()
        {
            sound = new AlphaAudio(gameObject);
            sound.Music("elemental_battle_loop");
        }

        void NewRun()
        {
            var cards = Resources.Load<TextAsset>("Alpha/Data/Lyra");
            var enemies = Resources.Load<TextAsset>("Alpha/Data/Enemies");
            if (cards == null || enemies == null) { loadError = "Missing Assets/Resources/Alpha/Data/Lyra.csv or Enemies.csv"; return; }
            run = new AlphaRun(cards.text, enemies.text, Seed);
            foreach (var w in run.Warnings) Debug.LogWarning("[Alpha] " + w);
            screen = Screen.Path;
            sound.Music("elemental_battle_loop");
        }

        void EnterStop()
        {
            var stop = run.Current;
            if (stop.Kind == AlphaRun.StopKind.Rest) { screen = Screen.Rest; sound.Music("reward_loop"); return; }
            run.StartFight();
            selected = null; seen = 0; pending.Clear(); floaters.Clear(); fxs.Clear(); shownHp.Clear(); lunge.Clear(); flash.Clear();
            screen = Screen.Fight;
            sound.Music(stop.Kind == AlphaRun.StopKind.Boss ? "elemental_boss_loop" : "elemental_battle_loop");
            sound.Sfx("ui_shuffle");
            Banner(stop.Kind == AlphaRun.StopKind.Boss ? "BOSS: " + stop.Name : stop.Kind == AlphaRun.StopKind.Elite ? "ELITE: " + stop.Name : stop.Name);
            Pull();
        }

        void Banner(string text) { banner = text; bannerAt = Time.time; }

        void Update()
        {
            if (screen != Screen.Fight || S == null) return;
            // Replay new combat events one by one so hits, sounds and numbers land in order.
            while (pending.Count > 0 && Time.time >= nextEventAt) Play(pending.Dequeue());
            float dt = Time.deltaTime;
            foreach (var c in new[] { S.Player }.Concat(S.Enemies))
            {
                if (!shownHp.ContainsKey(c.Id)) shownHp[c.Id] = c.Hp;
                shownHp[c.Id] = Mathf.Lerp(shownHp[c.Id], c.Hp, Mathf.Min(1f, dt * 6f));
            }
            shake = Mathf.Max(0, shake - dt * 30f);
            floaters.RemoveAll(f => Time.time - f.At > 1.2f);
            fxs.RemoveAll(f => Time.time - f.At > 0.7f);

            if (S.IsOver && pending.Count == 0 && Time.time > busyUntil + 0.8f)
            {
                run.EndFight();
                if (run.Hp <= 0) { screen = Screen.End; sound.StopMusic(); sound.Sfx("defeat"); }
                else if (run.Offer.Count > 0) { screen = Screen.Reward; sound.Music("reward_loop"); sound.Sfx("victory"); }
                else if (run.Finished) { screen = Screen.End; sound.StopMusic(); sound.Sfx("victory"); }
                else screen = Screen.Path;
            }
        }

        // ---------- combat event playback ----------

        void Pull()
        {
            for (; seen < S.Events.Count; seen++) pending.Enqueue(S.Events[seen]);
        }

        void Play(CombatEvent e)
        {
            float gap = 0.05f;
            switch (e.Kind)
            {
                case CombatEventKind.Intent:
                    lunge[e.Source] = Time.time;
                    sound.Sfx("enemy_attack");
                    Float(PosOf(e.Source) + new Vector2(0, -230), Short(e.Detail), new Color(1f, 0.75f, 0.4f), 30);
                    gap = 0.5f;
                    break;
                case CombatEventKind.Damage:
                {
                    var pos = PosOf(e.Target);
                    bool onPlayer = e.Target == S.Player.Id;
                    int amount = e.Amount;
                    Float(pos + new Vector2(Random.Range(-30, 30), -120), amount > 0 ? amount.ToString() : "Blocked", onPlayer ? new Color(1f, 0.35f, 0.3f) : Color.white, amount >= 20 ? 64 : 48);
                    var element = (e.Detail ?? (onPlayer ? null : lastCardElement))?.ToLowerInvariant();
                    if (!onPlayer) Impact(pos, element);
                    flash[e.Target] = Time.time;
                    if (amount <= 0) sound.Sfx("guard_gain");
                    else sound.Sfx(amount >= 20 ? "hit_massive" : amount >= 9 ? "hit_heavy" : "hit_light");
                    shake = Mathf.Max(shake, onPlayer ? Mathf.Min(18, 4 + amount) : amount >= 20 ? 10 : 0);
                    gap = 0.12f;
                    break;
                }
                case CombatEventKind.Block:
                    if (e.Target == S.Player.Id) { Impact(PosOf(e.Target), "guard"); sound.Sfx("guard_gain"); }
                    break;
                case CombatEventKind.Reaction:
                    Float(PosOf(e.Target) + new Vector2(0, -180), e.Detail.ToUpperInvariant() + "!", new Color(1f, 0.85f, 0.2f), 56);
                    sound.Sfx("reaction_" + e.Detail.ToLowerInvariant());
                    shake = Mathf.Max(shake, 8);
                    gap = 0.3f;
                    break;
                case CombatEventKind.Death:
                    sound.Sfx("enemy_death");
                    gap = 0.3f;
                    break;
                case CombatEventKind.Heal:
                    Float(PosOf(e.Target) + new Vector2(0, -120), "+" + e.Amount, new Color(0.4f, 1f, 0.5f), 44);
                    break;
                case CombatEventKind.Telegraph:
                    Banner($"{e.Source} is gathering power: {e.Detail}!");
                    break;
                case CombatEventKind.Status:
                    if (e.Detail == "Phase 2") Banner("The chains break!");
                    else if (!string.IsNullOrEmpty(e.Detail) && e.Target != null) Float(PosOf(e.Target) + new Vector2(0, -160), e.Detail, new Color(0.8f, 0.7f, 1f), 28);
                    break;
                case CombatEventKind.Draw:
                    if (e.Amount > 0) sound.Sfx("ui_draw");
                    break;
                case CombatEventKind.TurnStart:
                    Banner("Your turn");
                    break;
            }
            nextEventAt = Time.time + gap;
            busyUntil = Mathf.Max(busyUntil, nextEventAt);
        }

        static string Short(string intentText) => string.IsNullOrEmpty(intentText) ? "" : intentText.Split(':')[0];

        void Float(Vector2 pos, string text, Color c, float size) => floaters.Add(new Floater { Text = text, Pos = pos, Color = c, At = Time.time, Size = size });

        void Impact(Vector2 pos, string element)
        {
            var key = element == "guard" ? "guard" : (element ?? "fire") + "_strike";
            var tex = AlphaArt.Vfx(key);
            fxs.Add(new Fx { Tex = tex, Tint = ElementColor(element), Pos = pos, At = Time.time, Size = element == "guard" ? 380 : 300, Low = element == "earth" });
        }

        Vector2 PosOf(string id)
        {
            if (S != null && id == S.Player.Id) return new Vector2(430, 560);
            return enemyRects.TryGetValue(id ?? "", out var r) ? r.center : new Vector2(1400, 520);
        }

        // ---------- input ----------

        void PlayCard(CardInstance card, Combatant target)
        {
            if (busyUntil > Time.time + 0.6f) return;
            if (StatusCards.IsUnplayable(card) || card.CurrentCost(S) > S.Energy) { sound.Sfx("ui_play_fail"); Banner(StatusCards.IsUnplayable(card) ? "Can't be played" : "Not enough energy"); return; }
            var def = card.Definition;
            lastCardElement = AlphaRun.ElementOf(def);
            lastCardVerb = string.IsNullOrEmpty(def.SoundVerb) ? "strike" : def.SoundVerb.ToLowerInvariant();
            int pipsBefore = S.Pips.Pips.Count;
            if (!S.PlayCard(card, target)) { sound.Sfx("ui_play_fail"); return; }
            float hit = sound.Sfx($"card_{lastCardVerb}_{lastCardElement}", $"card_{lastCardVerb}");
            if (lastCardVerb == "ward") Impact(PosOf(S.Player.Id), "guard");
            if (S.Pips.Pips.Count > pipsBefore) sound.Sfx($"pip_gain_{Mathf.Clamp(S.Pips.Pips.Count, 1, 4)}", "pip_gain");
            selected = null;
            nextEventAt = Time.time + Mathf.Min(hit, 0.35f);       // numbers land on the sound's impact
            Pull();
        }

        void EndTurn()
        {
            if (S.IsOver || busyUntil > Time.time) return;
            selected = null;
            sound.Sfx("ui_end_turn");
            int pips = S.Pips.Pips.Count;
            S.EndPlayerTurn();
            if (S.Pips.Pips.Count < pips) sound.Sfx("pip_fade");
            if (!S.IsOver) S.StartPlayerTurn();
            nextEventAt = Time.time + 0.4f;
            Pull();
        }

        // ---------- drawing ----------

        void Styles()
        {
            if (label != null) return;
            label = new GUIStyle(GUI.skin.label) { fontSize = 24, richText = true, wordWrap = true };
            label.normal.textColor = Color.white;
            small = new GUIStyle(label) { fontSize = 18 };
            big = new GUIStyle(label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title = new GUIStyle(big) { fontSize = 84 };
            centered = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            cardName = new GUIStyle(label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            cardText = new GUIStyle(label) { fontSize = 16, alignment = TextAnchor.UpperCenter };
            cardText.normal.textColor = new Color(0.12f, 0.1f, 0.08f);
            button = new GUIStyle(GUI.skin.button) { fontSize = 28, fontStyle = FontStyle.Bold };
        }

        void OnGUI()
        {
            Styles();
            float scale = Mathf.Min(UnityEngine.Screen.width / W, UnityEngine.Screen.height / H);
            var offset = new Vector2((UnityEngine.Screen.width - W * scale) / 2, (UnityEngine.Screen.height - H * scale) / 2);
            var jitter = shake > 0 ? new Vector2(Random.Range(-shake, shake), Random.Range(-shake, shake)) : Vector2.zero;
            GUI.matrix = Matrix4x4.TRS(new Vector3(offset.x + jitter.x * scale, offset.y + jitter.y * scale, 0), Quaternion.identity, new Vector3(scale, scale, 1));

            DrawBackground();
            switch (screen)
            {
                case Screen.Title: DrawTitle(); break;
                case Screen.Path: DrawPath(); break;
                case Screen.Fight: DrawFight(); break;
                case Screen.Reward: DrawReward(); break;
                case Screen.Rest: DrawRest(); break;
                case Screen.End: DrawEnd(); break;
            }
            if (showDeck && run != null) DrawDeck();
            if (banner != null && Time.time - bannerAt < 1.6f)
            {
                float a = 1 - Mathf.Clamp01((Time.time - bannerAt - 1.1f) / 0.5f);
                Fill(new Rect(0, 140, W, 90), new Color(0, 0, 0, 0.55f * a));
                GUI.color = new Color(1, 1, 1, a);
                GUI.Label(new Rect(0, 140, W, 90), banner, big);
                GUI.color = Color.white;
            }
            GUI.matrix = Matrix4x4.identity;
        }

        void DrawBackground()
        {
            var bgName = run?.Current?.Background ?? "bg_elemental_battle";
            var bg = AlphaArt.Get(bgName) ?? AlphaArt.Get("bg_elemental_battle");
            if (bg != null) GUI.DrawTexture(new Rect(0, 0, W, H), bg, ScaleMode.ScaleAndCrop);
            else
            {
                // Placeholder: dusk sky over drowned towers (flat bands).
                Fill(new Rect(0, 0, W, H), new Color(0.13f, 0.12f, 0.22f));
                Fill(new Rect(0, 0, W, 380), new Color(0.32f, 0.22f, 0.36f));
                Fill(new Rect(0, 380, W, 140), new Color(0.5f, 0.32f, 0.38f));
                Fill(new Rect(0, 700, W, 380), new Color(0.09f, 0.16f, 0.22f));
                for (int i = 0; i < 7; i++) Fill(new Rect(120 + i * 270, 300 + (i % 3) * 40, 60, 420), new Color(0.1f, 0.1f, 0.18f, 0.8f));
            }
        }

        void DrawTitle()
        {
            DrawLyra(new Rect(160, 140, 560, 900));
            GUI.Label(new Rect(700, 180, 1100, 120), "Through the Ages", title);
            GUI.Label(new Rect(700, 300, 1100, 60), "Lyra alpha: the Elemental Age", big);
            GUI.Label(new Rect(760, 400, 980, 160), "Six stops through Saltmere to Highspire. Win fights, add cards, beat the Drowned Titan.\nArt, sound and music are early and swappable.", centered);
            if (loadError != null) GUI.Label(new Rect(700, 560, 1100, 60), "<color=#ff6666>" + loadError + "</color>", centered);
            if (GUI.Button(new Rect(1050, 620, 400, 90), "Start run", button)) { sound.Sfx("ui_end_turn"); NewRun(); }
            GUI.Label(new Rect(1050, 730, 400, 40), $"Seed {Seed}", centered);
            if (GUI.Button(new Rect(1150, 775, 200, 50), "New seed")) Seed = (ulong)Random.Range(1, 99999);
        }

        void DrawPath()
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.35f));
            GUI.Label(new Rect(0, 90, W, 70), "The road to Highspire", big);
            TopBar();
            var stops = run.Stops;
            float x0 = 260, step = (W - 520) / (stops.Count - 1);
            Fill(new Rect(x0, 503, W - 520, 6), new Color(1, 1, 1, 0.35f));
            for (int i = 0; i < stops.Count; i++)
            {
                var s = stops[i];
                var c = new Vector2(x0 + i * step, 506);
                bool done = i < run.StopIndex, now = i == run.StopIndex;
                float r = now ? 70 : 52;
                GUI.color = done ? new Color(0.4f, 0.4f, 0.45f) : KindColor(s.Kind);
                GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2, r * 2), AlphaArt.Circle);
                GUI.color = Color.white;
                GUI.Label(new Rect(c.x - r, c.y - r, r * 2, r * 2), KindIcon(s.Kind), big);
                GUI.Label(new Rect(c.x - 140, c.y + 80, 280, 70), (done ? "<color=#999999>" : "") + s.Name + (done ? "</color>" : ""), centered);
            }
            if (!run.Finished && GUI.Button(new Rect(W / 2 - 200, 760, 400, 90), run.Current.Kind == AlphaRun.StopKind.Rest ? "Go to camp" : "Fight", button))
            { sound.Sfx("ui_end_turn"); EnterStop(); }
        }

        void TopBar()
        {
            Fill(new Rect(0, 0, W, 64), new Color(0, 0, 0, 0.6f));
            int hp = screen == Screen.Fight && S != null ? S.Player.Hp : run.Hp;
            GUI.Label(new Rect(24, 12, 400, 40), $"<b>Lyra</b>   <color=#ff7777>HP {hp}/{AlphaRun.MaxHp}</color>", label);
            GUI.Label(new Rect(560, 12, 800, 40), $"Stop {Mathf.Min(run.StopIndex + 1, run.Stops.Count)}/{run.Stops.Count}: {run.Current?.Name}", centered);
            if (GUI.Button(new Rect(W - 230, 10, 200, 44), showDeck ? "Close deck" : $"Deck ({run.Deck.Count})")) showDeck = !showDeck;
        }

        void DrawFight()
        {
            TopBar();
            var p = S.Player;
            DrawLyra(new Rect(230, 190, 400, 640));
            Bar(new Rect(260, 840, 340, 26), shownHp.TryGetValue(p.Id, out var php) ? php : p.Hp, p.MaxHp, p.Block, new Color(0.85f, 0.2f, 0.25f));
            GUI.Label(new Rect(260, 868, 340, 30), StatusLine(p), small);
            DrawPips(new Vector2(270, 170));

            // Enemies
            var living = S.Enemies.Where(e => !e.IsDead || (flash.TryGetValue(e.Id, out var f) && Time.time - f < 0.6f)).ToList();
            enemyRects.Clear();
            int n = Mathf.Max(1, living.Count);
            float area = 1100, x0 = 760;
            for (int i = 0; i < living.Count; i++)
            {
                var e = living[i];
                var def = S.Roster.DefOf.TryGetValue(e, out var d) ? d : null;
                bool boss = def != null && def.Tier == "boss", elite = def != null && def.Tier == "elite";
                float w = boss ? 520 : elite ? 360 : Mathf.Min(300, area / n - 30), h = boss ? 620 : elite ? 460 : w * 1.25f;
                float cx = x0 + area * (i + 0.5f) / n;
                float lx = lunge.TryGetValue(e.Id, out var lt) && Time.time - lt < 0.35f ? -60 * Mathf.Sin((Time.time - lt) / 0.35f * Mathf.PI) : 0;
                var r = new Rect(cx - w / 2 + lx, 790 - h, w, h);
                enemyRects[e.Id] = new Rect(cx - w / 2, 790 - h, w, h);
                float alpha = e.IsDead ? 1 - Mathf.Clamp01((Time.time - flash[e.Id]) / 0.6f) : 1;
                bool hit = flash.TryGetValue(e.Id, out var ft) && Time.time - ft < 0.12f;
                GUI.color = hit ? new Color(1, 0.5f, 0.5f, alpha) : new Color(1, 1, 1, alpha);
                var tex = def != null ? AlphaArt.Enemy(def.Id) : null;
                if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
                else DrawEnemyPlaceholder(r, S.Roster.NameOf(e), boss, elite);
                GUI.color = Color.white;
                if (e.IsDead) continue;

                // Intent above, bars below
                var intent = S.IntentOf(e);
                if (intent != null)
                {
                    var text = intent.UsesSteps ? intent.Show(S, e) : intent.ToString();
                    int colon = text.IndexOf(':');
                    var name = colon > 0 ? text.Substring(0, colon) : "";
                    var what = colon > 0 ? text.Substring(colon + 1).Trim() : text;
                    Fill(new Rect(cx - 170, r.y - 86, 340, 76), new Color(0, 0, 0, 0.6f));
                    GUI.Label(new Rect(cx - 170, r.y - 86, 340, 30), "<color=#bbbbbb>" + name + "</color>", centered);
                    GUI.Label(new Rect(cx - 170, r.y - 58, 340, 44), "<color=" + IntentColor(what) + "><b>" + what + "</b></color>", centered);
                }
                if (S.Brains.TryGetValue(e, out var b))
                    for (int k = 1; k <= 2; k++)
                        if (b.Peek(k) is Intent t && t.Telegraph >= k)
                            GUI.Label(new Rect(cx - 220, r.y - 124, 440, 34), $"<color=#ff5555><b>WARNING: {t.Name} in {k + 1} turns</b></color>", centered);
                Bar(new Rect(cx - 140, 800, 280, 22), shownHp.TryGetValue(e.Id, out var eh) ? eh : e.Hp, e.MaxHp, e.Block, new Color(0.75f, 0.15f, 0.2f));
                GUI.Label(new Rect(cx - 160, 826, 320, 30), $"<b>{S.Roster.NameOf(e)}</b>", centered);
                GUI.Label(new Rect(cx - 170, 852, 340, 30), StatusLine(e), small);

                bool targeting = selected != null && selected.Definition.Target == CardTarget.One;
                if (targeting)
                {
                    bool over = r.Contains(Event.current.mousePosition);
                    if (over) { GUI.color = new Color(1, 0.9f, 0.3f, 0.35f); GUI.DrawTexture(r, AlphaArt.White); GUI.color = Color.white; }
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) PlayCard(selected, e);
                }
            }

            DrawEffects();
            DrawHand();

            // Energy orb, piles, end turn
            GUI.color = new Color(0.95f, 0.75f, 0.25f);
            GUI.DrawTexture(new Rect(60, 880, 150, 150), AlphaArt.Circle);
            GUI.color = Color.white;
            GUI.Label(new Rect(60, 880, 150, 150), $"<color=#2a1a00>{S.Energy}/{CombatState.StartingEnergy}</color>", big);
            GUI.Label(new Rect(40, 1035, 220, 36), $"Draw pile {S.Deck.DrawPile.Count}", small);
            GUI.Label(new Rect(W - 260, 1035, 240, 36), $"Discard {S.Deck.Discard.Count}   Exhaust {S.Deck.Exhaust.Count}", small);
            GUI.enabled = !S.IsOver && Time.time >= busyUntil;
            if (GUI.Button(new Rect(W - 290, 900, 250, 100), "End turn", button)) EndTurn();
            GUI.enabled = true;
            if (selected != null) GUI.Label(new Rect(W / 2 - 400, 700, 800, 40), "<b>Pick a target</b> (right-click to cancel)", centered);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1) selected = null;
        }

        void DrawHand()
        {
            var hand = S.Deck.Hand.ToList();
            if (hand.Count == 0) return;
            float cw = 200, ch = 290;
            float spacing = Mathf.Min(cw + 12, 1150f / hand.Count);
            float x0 = W / 2 - spacing * (hand.Count - 1) / 2 - cw / 2;
            hovered = -1;
            var mouse = Event.current.mousePosition;
            for (int i = hand.Count - 1; i >= 0; i--)
                if (new Rect(x0 + i * spacing, H - ch - 10, cw, ch).Contains(mouse)) { hovered = i; break; }
            if (hovered != lastHovered && hovered >= 0) sound.Sfx("ui_hover");
            lastHovered = hovered;
            for (int i = 0; i < hand.Count; i++)
            {
                if (i == hovered) continue;
                DrawCardAt(hand[i], new Rect(x0 + i * spacing, H - ch - 10 + (hand[i] == selected ? -40 : 0), cw, ch), i);
            }
            if (hovered >= 0)
            {
                float s = 1.35f;
                var r = new Rect(x0 + hovered * spacing - cw * (s - 1) / 2, H - ch * s - 20, cw * s, ch * s);
                DrawCardAt(hand[hovered], r, hovered);
            }
        }

        void DrawCardAt(CardInstance c, Rect r, int index)
        {
            bool affordable = c.CurrentCost(S) <= S.Energy && !StatusCards.IsUnplayable(c);
            DrawCard(c.Definition, r, c.CurrentCost(S), affordable ? 1f : 0.6f, c == selected);
            if (index == hovered && GUI.Button(r, GUIContent.none, GUIStyle.none) && !S.IsOver)   // only the card on top takes clicks
            {
                bool needsTarget = c.Definition.Target == CardTarget.One && S.LivingEnemies.Count() > 1;
                if (!affordable) { sound.Sfx("ui_play_fail"); Banner(StatusCards.IsUnplayable(c) ? "Can't be played" : "Not enough energy"); }
                else if (needsTarget) selected = selected == c ? null : c;
                else PlayCard(c, c.Definition.Target == CardTarget.One ? S.LivingEnemies.FirstOrDefault() : null);
            }
        }

        /// <summary>A card: frame by rarity, art window, cost gem, name, type line, rules text.</summary>
        void DrawCard(CardDefinition d, Rect r, int cost, float alpha, bool picked)
        {
            float k = r.width / 200f;
            var tier = d.Rarity == CardRarity.Ultimate ? "legendary" : d.Rarity.ToString().ToLowerInvariant();
            var frame = AlphaArt.Frame(tier);
            GUI.color = new Color(1, 1, 1, alpha);
            Fill(new Rect(r.x + 6 * k, r.y + 6 * k, r.width - 12 * k, r.height - 12 * k), new Color(0.93f, 0.89f, 0.8f, alpha));
            var art = AlphaArt.Card(d.Id);
            var artRect = new Rect(r.x + 14 * k, r.y + 40 * k, r.width - 28 * k, (r.width - 28 * k) * 400f / 592f);
            if (art != null) GUI.DrawTexture(artRect, art, ScaleMode.ScaleAndCrop);
            else
            {
                var ec = ElementColor(AlphaRun.ElementOf(d));
                Fill(artRect, new Color(ec.r * 0.6f, ec.g * 0.6f, ec.b * 0.6f, alpha));
                GUI.DrawTexture(new Rect(artRect.center.x - 30 * k, artRect.center.y - 30 * k, 60 * k, 60 * k), AlphaArt.Circle);
            }
            if (frame != null)
            {
                var fs = new GUIStyle { border = new RectOffset(32, 32, 32, 32) };
                fs.normal.background = frame;
                GUI.Box(r, GUIContent.none, fs);
            }
            else
            {
                var fc = TierColor(tier);
                fc.a = alpha;
                Outline(r, 6 * k, fc);
            }
            if (picked) Outline(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), 4, new Color(1, 0.9f, 0.3f));

            int old1 = cardName.fontSize, old2 = cardText.fontSize;
            cardName.fontSize = (int)(20 * k); cardText.fontSize = (int)(15 * k);
            GUI.Label(new Rect(r.x + 36 * k, r.y + 8 * k, r.width - 44 * k, 30 * k), $"<color=#1a1410>{d.DisplayName}</color>", cardName);
            GUI.color = new Color(0.2f, 0.45f, 0.9f, alpha);
            GUI.DrawTexture(new Rect(r.x - 6 * k, r.y - 6 * k, 46 * k, 46 * k), AlphaArt.Circle);
            GUI.color = new Color(1, 1, 1, alpha);
            cardName.fontSize = (int)(26 * k);
            GUI.Label(new Rect(r.x - 6 * k, r.y - 6 * k, 46 * k, 46 * k), cost.ToString(), cardName);
            float ty = artRect.yMax + 2 * k;
            cardText.fontSize = (int)(13 * k);
            GUI.Label(new Rect(r.x + 14 * k, ty, r.width - 28 * k, 20 * k), $"<i>{d.Type} · {d.Rarity}</i>", cardText);
            cardText.fontSize = (int)(15 * k);
            GUI.Label(new Rect(r.x + 16 * k, ty + 20 * k, r.width - 32 * k, r.yMax - ty - 30 * k), d.Text, cardText);
            cardName.fontSize = old1; cardText.fontSize = old2;
            GUI.color = Color.white;
        }

        void DrawEffects()
        {
            foreach (var f in fxs)
            {
                float t = (Time.time - f.At) / 0.66f;
                var rect = new Rect(f.Pos.x - f.Size / 2, f.Pos.y - f.Size / 2 + (f.Low ? 40 : 0), f.Size, f.Size);
                if (f.Tex != null)
                {
                    int frame = Mathf.Clamp((int)(t * 8), 0, 7);
                    GUI.DrawTextureWithTexCoords(rect, f.Tex, new Rect(frame / 8f, 0, 1 / 8f, 1));
                }
                else
                {
                    GUI.color = new Color(f.Tint.r, f.Tint.g, f.Tint.b, 1 - t);
                    float s = f.Size * (0.4f + t);
                    GUI.DrawTexture(new Rect(f.Pos.x - s / 2, f.Pos.y - s / 2, s, s), AlphaArt.Circle);
                    GUI.color = Color.white;
                }
            }
            foreach (var f in floaters)
            {
                float t = (Time.time - f.At) / 1.2f;
                var st = new GUIStyle(big) { fontSize = (int)f.Size };
                var pos = f.Pos + new Vector2(0, -80 * t);
                GUI.color = new Color(0, 0, 0, (1 - t) * 0.8f);
                GUI.Label(new Rect(pos.x - 248, pos.y - 38, 500, 80), f.Text, st);
                GUI.color = new Color(f.Color.r, f.Color.g, f.Color.b, 1 - t * t);
                GUI.Label(new Rect(pos.x - 250, pos.y - 40, 500, 80), f.Text, st);
            }
            GUI.color = Color.white;
        }

        void DrawLyra(Rect r)
        {
            var lyra = AlphaArt.Get("lyra_battle");
            if (lyra != null) GUI.DrawTexture(r, lyra, ScaleMode.ScaleToFit);
            else { Fill(r, new Color(0.2f, 0.25f, 0.45f, 0.8f)); GUI.Label(r, "Lyra", big); }
            if (S != null && screen == Screen.Fight && flash.TryGetValue(S.Player.Id, out var t) && Time.time - t < 0.15f)
            { GUI.color = new Color(1, 0.2f, 0.2f, 0.3f); GUI.DrawTexture(r, AlphaArt.White); GUI.color = Color.white; }
        }

        void DrawPips(Vector2 at)
        {
            GUI.Label(new Rect(at.x, at.y - 30, 300, 30), "Pips (oldest fades first)", small);
            for (int i = 0; i < PipTray.Slots; i++)
            {
                var rr = new Rect(at.x + i * 64, at.y, 54, 54);
                bool has = i < S.Pips.Pips.Count;
                GUI.color = has ? ElementColor(S.Pips.Pips[i].ToLowerInvariant()) : new Color(1, 1, 1, 0.15f);
                GUI.DrawTexture(rr, AlphaArt.Circle);
                GUI.color = Color.white;
                if (has) GUI.Label(rr, S.Pips.Pips[i].Substring(0, 1), centered);
            }
        }

        void DrawReward()
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.55f));
            TopBar();
            GUI.Label(new Rect(0, 130, W, 70), "Victory! Choose a card to add to your deck", big);
            var offer = run.Offer;
            float cw = 300, ch = 435, gap = 70;
            float x0 = W / 2 - (offer.Count * cw + (offer.Count - 1) * gap) / 2;
            for (int i = 0; i < offer.Count; i++)
            {
                var r = new Rect(x0 + i * (cw + gap), 260, cw, ch);
                bool over = r.Contains(Event.current.mousePosition);
                if (over) r = new Rect(r.x - 10, r.y - 15, r.width + 20, r.height + 29);
                DrawCard(offer[i], r, offer[i].Cost, 1, over);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) { sound.Sfx("pip_gain"); run.TakeReward(offer[i]); AfterReward(); return; }
            }
            if (GUI.Button(new Rect(W / 2 - 150, 780, 300, 70), "Skip", button)) { run.TakeReward(null); AfterReward(); }
        }

        void AfterReward()
        {
            screen = run.Finished ? Screen.End : Screen.Path;
            sound.Music("elemental_battle_loop");
        }

        void DrawRest()
        {
            Fill(new Rect(0, 0, W, H), new Color(0.05f, 0.02f, 0, 0.55f));
            TopBar();
            DrawLyra(new Rect(260, 200, 480, 780));
            GUI.color = new Color(1f, 0.55f, 0.2f, 0.6f + 0.2f * Mathf.Sin(Time.time * 6));
            GUI.DrawTexture(new Rect(820, 600, 240, 240), AlphaArt.Circle);
            GUI.color = Color.white;
            GUI.Label(new Rect(800, 300, 1000, 80), "A quiet campfire before Highspire", big);
            if (GUI.Button(new Rect(1150, 560, 460, 100), $"Rest: heal {Mathf.Min(run.RestAmount, AlphaRun.MaxHp - run.Hp)} HP", button))
            { sound.Sfx("guard_gain"); run.Rest(); screen = Screen.Path; sound.Music("elemental_battle_loop"); }
            if (GUI.Button(new Rect(1150, 690, 460, 80), "Move on", button)) { run.StopIndex++; screen = Screen.Path; sound.Music("elemental_battle_loop"); }
        }

        void DrawEnd()
        {
            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
            bool won = run.Won;
            GUI.Label(new Rect(0, 300, W, 120), won ? "The Drowned Titan falls" : "Lyra has fallen", title);
            GUI.Label(new Rect(0, 430, W, 60), won ? $"Run complete with {run.Hp} HP and {run.Deck.Count} cards." : $"Reached stop {run.StopIndex + 1}: {run.Current?.Name}", big);
            if (GUI.Button(new Rect(W / 2 - 200, 600, 400, 90), "New run", button)) { Seed++; NewRun(); }
            if (GUI.Button(new Rect(W / 2 - 200, 710, 400, 70), "Title", button)) { screen = Screen.Title; sound.Music("elemental_battle_loop"); }
        }

        void DrawDeck()
        {
            Fill(new Rect(0, 64, W, H - 64), new Color(0, 0, 0, 0.85f));
            var cards = run.Deck.OrderBy(c => c.Cost).ThenBy(c => c.DisplayName).ToList();
            float cw = 170, ch = 247;
            for (int i = 0; i < cards.Count; i++)
                DrawCard(cards[i], new Rect(80 + (i % 9) * (cw + 20), 100 + (i / 9) * (ch + 20), cw, ch), cards[i].Cost, 1, false);
        }

        // ---------- helpers ----------

        void DrawEnemyPlaceholder(Rect r, string name, bool boss, bool elite)
        {
            var c = boss ? new Color(0.25f, 0.1f, 0.3f, GUI.color.a) : elite ? new Color(0.3f, 0.25f, 0.12f, GUI.color.a) : new Color(0.18f, 0.2f, 0.28f, GUI.color.a);
            var keep = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x + r.width * 0.15f, r.y + r.height * 0.25f, r.width * 0.7f, r.height * 0.75f), AlphaArt.Circle);
            GUI.DrawTexture(new Rect(r.x + r.width * 0.32f, r.y + r.height * 0.05f, r.width * 0.36f, r.width * 0.36f), AlphaArt.Circle);
            GUI.color = new Color(0.7f, 0.5f, 1f, keep.a * 0.9f);
            GUI.DrawTexture(new Rect(r.x + r.width * 0.42f, r.y + r.height * 0.12f, 12, 12), AlphaArt.Circle);
            GUI.DrawTexture(new Rect(r.x + r.width * 0.54f, r.y + r.height * 0.12f, 12, 12), AlphaArt.Circle);
            GUI.color = keep;
        }

        void Bar(Rect r, float hp, int max, int guard, Color c)
        {
            Fill(r, new Color(0, 0, 0, 0.7f));
            Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(hp / Mathf.Max(1, max)), r.height - 4), c);
            GUI.Label(r, $"<b>{Mathf.RoundToInt(hp)}/{max}</b>", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
            if (guard > 0)
            {
                GUI.color = new Color(0.45f, 0.7f, 1f);
                GUI.DrawTexture(new Rect(r.x - 46, r.y - 12, 48, 48), AlphaArt.Circle);
                GUI.color = Color.white;
                GUI.Label(new Rect(r.x - 46, r.y - 12, 48, 48), $"<b>{guard}</b>", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });
            }
        }

        static string StatusLine(Combatant c) =>
            string.Join("  ", c.Statuses.Where(kv => kv.Value > 0 && !kv.Key.StartsWith("Thorns")).Select(kv => kv.Key == "Plating" ? $"Plates {EnemyRoster.PlatesLeft(kv.Value)}" : $"{kv.Key} {kv.Value}"));

        static void Fill(Rect r, Color c)
        {
            var keep = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, AlphaArt.White);
            GUI.color = keep;
        }

        static void Outline(Rect r, float t, Color c)
        {
            Fill(new Rect(r.x, r.y, r.width, t), c); Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
            Fill(new Rect(r.x, r.y, t, r.height), c); Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        static Color ElementColor(string e)
        {
            switch (e)
            {
                case "fire": return new Color(1f, 0.45f, 0.2f);
                case "water": return new Color(0.25f, 0.6f, 1f);
                case "earth": return new Color(0.7f, 0.55f, 0.3f);
                case "lightning": return new Color(0.85f, 0.85f, 1f);
                case "guard": return new Color(0.45f, 0.75f, 1f);
                default: return new Color(0.85f, 0.6f, 1f);
            }
        }

        static Color TierColor(string tier)
        {
            switch (tier)
            {
                case "common": return new Color(0.7f, 0.45f, 0.25f);
                case "uncommon": return new Color(0.55f, 0.8f, 0.8f);
                case "rare": return new Color(1f, 0.8f, 0.25f);
                case "legendary": return new Color(0.9f, 0.6f, 1f);
                default: return new Color(0.45f, 0.45f, 0.5f);
            }
        }

        static Color KindColor(AlphaRun.StopKind k) =>
            k == AlphaRun.StopKind.Boss ? new Color(0.6f, 0.15f, 0.25f) : k == AlphaRun.StopKind.Elite ? new Color(0.75f, 0.55f, 0.15f) :
            k == AlphaRun.StopKind.Rest ? new Color(0.25f, 0.6f, 0.35f) : new Color(0.3f, 0.35f, 0.6f);

        static string KindIcon(AlphaRun.StopKind k) =>
            k == AlphaRun.StopKind.Boss ? "B" : k == AlphaRun.StopKind.Elite ? "E" : k == AlphaRun.StopKind.Rest ? "R" : "F";

        static string IntentColor(string what) =>
            what.Contains("Attack") ? "#ff8866" : what.Contains("Guard") ? "#88bbff" : "#cc99ff";
    }
}
