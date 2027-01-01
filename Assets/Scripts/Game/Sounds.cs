using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 音效和音樂。短聲音（刀劍、放箭、慘叫）照距離和左右播，越遠越悶；持續的聲音（混戰、人聲、馬蹄、行軍、風、河）一直循環，只調大小。
    /// 拉近時聽得到每個射手自己的弦聲、破空聲和上弦聲，拉遠就混成整隊的齊射。音樂放哪一首由 Conductor 看戰況決定，兩首之間淡接。
    /// 錄音在 Resources/Sound，由 tools/build_sounds.py 產生，授權見同資料夾的 LICENSE.txt。戰鼓的單擊是用算的。
    /// </summary>
    internal sealed class Sounds
    {
        private const int Rate = 44100, Voices = 28;

        private sealed class Loop { public AudioSource Source; public float Want, Most; }
        private struct Voice { public AudioSource Source; public AudioLowPassFilter Filter; }
        private sealed class Deck { public AudioSource Source; public string Song; public float Gain, Since; }
        private struct Cue { public string Kind; public double X, Z; public float When, Volume; }

        public bool On = true, Music = true;
        /// <summary>沒載入成功的檔名，發佈前的檢查會看。</summary>
        public readonly List<string> Missing = new List<string>();

        /// <summary>這次開遊戲以來放過哪些曲子，給發佈前的檢查記錄。</summary>
        public readonly List<string> Played = new List<string>();

        private readonly Voice[] pool = new Voice[Voices];
        private readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        private readonly Dictionary<string, float> last = new Dictionary<string, float>();
        private readonly Dictionary<string, Loop> loops = new Dictionary<string, Loop>();
        private readonly HashSet<Unit> charging = new HashSet<Unit>();
        private readonly List<float> beats = new List<float>();
        private readonly System.Random random = new System.Random();
        private readonly List<Cue> cues = new List<Cue>();
        private readonly Conductor conductor;
        private readonly AudioClip drum;
        // 兩個唱盤：一個在放，一個淡出或準備下一首
        private Deck playing = new Deck(), fading = new Deck();
        private ResourceRequest coming;
        private string cued;
        private float level;
        private double heard;
        private int next;
        private double x, z, d = 100;
        private Vector3 right = Vector3.right;

        public Sounds(GameObject on)
        {
            conductor = new Conductor(random.NextDouble);
            for (int i = 0; i < Voices; i++)
            {
                var own = new GameObject("Voice");      // 濾波器管整個物件，所以一個聲音一個
                own.transform.SetParent(on.transform, false);
                pool[i] = new Voice { Source = Source(own, false), Filter = own.AddComponent<AudioLowPassFilter>() };
            }
            foreach ((string name, int n) in Clatter.Kinds)
                clips[name] = Enumerable.Range(1, n).Select(i => Clip(name + i)).Where(c => c != null).ToArray();
            foreach ((string name, float most) in new[] { ("loop_melee", .75f), ("loop_voices", .55f), ("loop_hooves", .8f), ("loop_march", .5f), ("air_wind", .3f), ("air_river", .35f) })
            {
                var l = new Loop { Source = Source(on, true), Most = most };
                l.Source.clip = Clip(name);
                l.Source.volume = 0;
                l.Source.priority = 32;
                loops[name] = l;
            }
            foreach (Deck k in new[] { playing, fading }) { k.Source = Source(on, false); k.Source.volume = 0; k.Source.priority = 0; }
            drum = Drum();
        }

        private static AudioSource Source(GameObject on, bool loop)
        {
            var s = on.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0;
            s.loop = loop;
            return s;
        }

        private AudioClip Clip(string name)
        {
            var c = Resources.Load<AudioClip>("Sound/" + name);
            if (c == null) { Missing.Add(name); Debug.LogWarning("找不到音效 " + name); }
            return c;
        }

        private static AudioClip Drum()
        {
            var s = new float[(int)(Rate * .6)];
            double phase = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = i / (double)Rate;
                phase += 2 * Math.PI * 105 * Math.Pow(.4, Math.Min(1, t / .3)) / Rate;
                s[i] = (float)(Math.Sin(phase) * .7 * Math.Pow(.0014, Math.Min(1, t / .55)));
            }
            AudioClip c = AudioClip.Create("Drum", s.Length, 1, Rate, false);
            c.SetData(s, 0);
            return c;
        }

        /// <summary>鏡頭看著哪裡、拉多遠、右邊是哪個方向。</summary>
        public void Listen(double lookX, double lookZ, double distance, Vector3 toRight) { x = lookX; z = lookZ; d = distance; right = toRight; }

        public void Drums(int n)
        {
            for (int i = 0; i < n; i++) beats.Add(Time.unscaledTime + i * .42f);
        }

        /// <summary>號角：0 開戰，1 進攻，2 得勝。</summary>
        public void Horn(int i)
        {
            if (On && i < clips["horn"].Length) Play(clips["horn"][i], .5f, 0, 1);
        }

        /// <summary>主選單的竹簡：碰到一支（reed）、選了一支（reed_pick）、攤開、捲起來。</summary>
        public void Tap(string what)
        {
            if (!On) return;
            (string kind, float volume, float pitch) = what == "reed" ? ("bamboo", .14f, 1.12f) : what == "reed_pick" ? ("bamboo", .5f, .82f) : what == "scroll_open" ? ("unroll", .3f, 1) : ("rollup", .3f, 1);
            if (clips[kind].Length > 0) Play(clips[kind][random.Next(clips[kind].Length)], volume, .3f, pitch * (.95f + (float)random.NextDouble() * .1f));
        }

        private void Play(AudioClip clip, float volume, float pan, float pitch, float clear = 22000)
        {
            if (clip == null || volume < .01f) return;
            Voice v = pool[next = (next + 1) % Voices];
            AudioSource s = v.Source;
            v.Filter.cutoffFrequency = clear;
            s.clip = clip; s.volume = volume; s.panStereo = pan; s.pitch = pitch;
            s.Play();
        }

        /// <summary>在戰場上某一點發出聲音。gap 是同一種聲音至少隔幾秒，太密就只播一部分。</summary>
        private void At(string kind, double sx, double sz, float volume, float gap)
        {
            float t = Time.unscaledTime, near = (float)Hearing.Near(x, z, d, sx, sz);
            if (last.TryGetValue(kind, out float then) && t - then < gap || clips[kind].Length == 0 || near < .03f || volume < .01f) return;
            last[kind] = t;
            float pan = Mathf.Clamp((right.x * (float)(sx - x) - right.z * (float)(sz - z)) / Mathf.Max(20, (float)d * .8f), -.8f, .8f);
            Play(clips[kind][random.Next(clips[kind].Length)], volume * Mathf.Sqrt(near), pan, .92f + (float)random.NextDouble() * .16f, (float)Hearing.Clear(near));
        }

        /// <summary>這一幀戰鬥裡發生的事。</summary>
        public void Fight(List<BattleEvent> events)
        {
            if (!On) return;
            // 從隨機的地方開始看，被間隔擋掉的才不會老是同一隊
            for (int i = 0, k = events.Count > 0 ? random.Next(events.Count) : 0; i < events.Count; i++, k = (k + 1) % events.Count)
            {
                BattleEvent e = events[k];
                switch (e.Kind)
                {
                    case EventKind.Shot: Shot(e); break;
                    case EventKind.Hit: At(Clatter.Of(e, 0), e.X, e.Z, e.Arrow != null ? .4f : .5f, e.Arrow != null ? .07f : .06f); break;
                    case EventKind.Parry: At(Clatter.Of(e, random.NextDouble()), e.X, e.Z, .42f, .08f); break;
                    case EventKind.Block: At("shield", e.X, e.Z, .5f, .07f); break;
                    case EventKind.Crash: At("crash", e.X, e.Z, .9f, .22f); break;
                    case EventKind.Ram: At("crash", e.X, e.Z, 1, .3f); At("shield", e.X, e.Z, .9f, .2f); break;
                    case EventKind.Breach: At("crash", e.X, e.Z, 1, 0); Later("crash", e.X, e.Z, .18f, .9f); break;
                    case EventKind.Death: if (e.U.T.Cav) At("horse", e.X, e.Z, .4f, .5f); else At("die", e.X, e.Z, .4f, .16f); break;
                }
            }
        }

        /// <summary>有人放箭：近的聽到他自己的弦聲，箭接著破空飛出去；遠的混成整隊的齊射聲。</summary>
        private void Shot(BattleEvent e)
        {
            float close = (float)Hearing.Close(x, z, d, e.X, e.Z);
            At("volley", e.X, e.Z, .5f * (1 - .8f * close), .3f);
            if (close < .06f) return;
            At(Clatter.Loose(e.U.T), e.X, e.Z, .85f * close, .03f);
            if (cues.Count < 12 && random.Next(3) > 0) Later("whiz", e.X + Math.Cos(e.U.A) * 4, e.Z + Math.Sin(e.U.A) * 4, .05f, .4f * close);
        }

        private void Later(string kind, double sx, double sz, float wait, float volume) => cues.Add(new Cue { Kind = kind, X = sx, Z = sz, When = Time.unscaledTime + wait, Volume = volume });

        /// <summary>鏡頭邊的弩兵拉弦上弦的聲音，和裝填的動作對準：聲音裡「喀」一聲在 .59 秒，正好是弦扣上的時候。</summary>
        private void Cock(Battle w)
        {
            double step = w.T - heard;
            heard = w.T;
            if (step <= 0 || step > 1 || d > 45) return;
            foreach (Unit u in w.Units)
            {
                if (!u.T.Archer || u.T.Cav || u.Hidden || M.Hyp(u.Cx - x, u.Cz - z) > 60) continue;
                foreach (Man m in u.Men)
                {
                    if (!Figure.Loading(m)) continue;
                    double at = Figure.Latched - .59 / m.Reload, now = m.Load;
                    if (now < at || now - step / m.Reload >= at) continue;
                    At("cock", m.X, m.Z, .5f * (float)Hearing.Close(x, z, d, m.X, m.Z), .09f);
                }
            }
        }

        /// <summary>每幀：持續聲音的大小、衝鋒的吶喊、音樂換曲。</summary>
        /// <param name="film">主選單背後的短片：只聽得到遠遠的行軍聲。</param>
        public void Update(Battle w, Phase phase, bool paused, bool film, float dt)
        {
            bool field = phase != Phase.Title && !paused;
            if (field)
            {
                Hearing h = Hearing.At(w, x, z, d);
                Want("loop_melee", h.Melee); Want("loop_voices", h.Voices); Want("loop_hooves", h.Hooves); Want("loop_march", h.March);
                foreach (Unit u in w.Units)
                {
                    bool rush = u.Live && u.Running && u.Foe != null && u.Dist(u.Foe) < Pace.ChargeCav;
                    if (!rush) { if (u.Busy == 0) charging.Remove(u); continue; }
                    if (!charging.Add(u) || !On) continue;
                    At("shout", u.Cx, u.Cz, .75f, .8f);
                    if (u.T.Cav) At("horse", u.Cx, u.Cz, .5f, .5f);
                }
            }
            else
            {
                foreach (Loop l in loops.Values) l.Want = 0;
                if (film) { Hearing h = Hearing.At(w, x, z, d); Want("loop_march", h.March * .7); Want("loop_hooves", h.Hooves * .5); }
            }
            if (On && field) Cock(w);
            for (int i = cues.Count - 1; i >= 0; i--)
            {
                Cue c = cues[i];
                if (c.When > Time.unscaledTime) continue;
                cues.RemoveAt(i);
                if (On) At(c.Kind, c.X, c.Z, c.Volume, .04f);
            }
            Want("air_wind", paused ? .3 : 1);
            Want("air_river", w.Map.HasRiver ? Hearing.Near(0, z, d, 0, 0) * (paused ? .3 : 1) : 0);
            foreach (Loop l in loops.Values) Fade(l.Source, On ? l.Want * l.Most : 0, dt * 1.6f);
            Tune(w, phase, paused && phase != Phase.Map, dt);      // 大地圖上戰場是停著的，但音樂照平常的大小放
            for (int i = beats.Count - 1; i >= 0; i--)
            {
                if (beats[i] > Time.unscaledTime) continue;
                beats.RemoveAt(i);
                if (On) Play(drum, 1, 0, 1);
            }
        }

        private void Want(string name, double v) => loops[name].Want = (float)v;

        private static void Fade(AudioSource s, float to, float step)
        {
            if (s.clip == null) return;
            s.volume = Mathf.MoveTowards(s.volume, to, step);
            if (s.volume > .002f && !s.isPlaying) s.Play();
            else if (s.volume <= .002f && to <= 0 && s.isPlaying) s.Stop();
        }

        /// <summary>照戰況換曲。新的一首讀好了才開始，兩首一起淡入淡出；暫停時壓低。</summary>
        private void Tune(Battle w, Phase phase, bool paused, float dt)
        {
            if (phase == Phase.Title || phase == Phase.Map) conductor.Menu();
            else if (phase == Phase.Play && w.Won == null && !paused) conductor.Fight(w, dt);
            string want = Music ? conductor.Song : null;
            AudioSource s = playing.Source;
            if (playing.Song != null && playing.Song == want && s.clip != null && (playing.Since += dt) > 2 && (!s.isPlaying || !conductor.Alone && s.time > s.clip.length - 3.5f))
            {
                conductor.Next();      // 快放完了，換同一種的下一首
                want = conductor.Song;
                if (want == playing.Song) { s.time = 0; s.Play(); playing.Since = 0; }      // 只有一首的就重頭放
            }
            if (want != playing.Song)
            {
                if (cued != want) { cued = want; coming = want == null ? null : Resources.LoadAsync<AudioClip>("Sound/" + want); }
                if ((want == null || coming.isDone) && fading.Gain <= 0) Change(want, coming?.asset as AudioClip);
            }
            float most = conductor.Mood == Mood.Menu || conductor.Mood == Mood.Win || conductor.Mood == Mood.Lost ? .5f : conductor.Mood == Mood.Eve ? .34f : .34f + .14f * Mathf.Clamp01((float)conductor.Heat * 3);
            level = Mathf.MoveTowards(level, paused ? most * .45f : most, dt * .15f);
            Slide(playing, 1, dt / 2.5f);
            Slide(fading, 0, dt / 3);
        }

        private void Change(string want, AudioClip clip)
        {
            if (want != null && clip == null && !Missing.Contains(want)) { Missing.Add(want); Debug.LogWarning("找不到音樂 " + want); }
            (playing, fading) = (fading, playing);
            playing.Song = want;
            playing.Gain = playing.Since = 0;
            playing.Source.clip = clip;
            if (clip == null) return;
            playing.Source.Play();
            Played.Add(want);
        }

        private void Slide(Deck k, float to, float step)
        {
            k.Gain = Mathf.MoveTowards(k.Gain, to, step);
            k.Source.volume = level * Mathf.Sin(k.Gain * Mathf.PI / 2);      // 等功率：交接的時候不會突然變小聲
            if (k.Gain > 0 || to > 0 || k.Source.clip == null) return;
            k.Source.Stop();
            k.Source.clip = null;      // 音樂是邊放邊讀的，放完留著不佔多少記憶體
            k.Song = null;
        }

        /// <summary>分出勝負。</summary>
        public void End(bool win) => conductor.End(win);

        /// <summary>新的一場：忘掉上一場誰喊過。</summary>
        public void Reset() { charging.Clear(); cues.Clear(); heard = 0; conductor.Reset(); }
    }
}
