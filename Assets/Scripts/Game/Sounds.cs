using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Game
{
    /// <summary>
    /// 音效和音樂。短聲音（刀劍、放箭、慘叫）照距離和左右播；持續的聲音（混戰、人聲、馬蹄、行軍、風、河）一直循環，只調大小。
    /// 錄音在 Resources/Sound，由 tools/build_sounds.py 產生，授權見同資料夾的 LICENSE.txt。戰鼓的單擊是用算的。
    /// </summary>
    internal sealed class Sounds
    {
        private const int Rate = 44100, Voices = 20;

        private sealed class Loop { public AudioSource Source; public float Want, Most; }

        public bool On = true, Music = true;
        /// <summary>沒載入成功的檔名，發佈前的檢查會看。</summary>
        public readonly List<string> Missing = new List<string>();

        private readonly AudioSource[] pool = new AudioSource[Voices];
        private readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        private readonly Dictionary<string, float> last = new Dictionary<string, float>();
        private readonly Dictionary<string, Loop> loops = new Dictionary<string, Loop>();
        private readonly HashSet<Unit> charging = new HashSet<Unit>();
        private readonly List<float> beats = new List<float>();
        private readonly System.Random random = new System.Random();
        private readonly AudioSource music;
        private readonly AudioClip drum;
        private int next;
        private string tune, song = "music_battle1";
        private double x, z, d = 100;
        private Vector3 right = Vector3.right;

        public Sounds(GameObject on)
        {
            for (int i = 0; i < Voices; i++) pool[i] = Source(on, false);
            foreach ((string name, int n) in new[] { ("clash", 8), ("shield", 5), ("arrow", 4), ("die", 10), ("horse", 5), ("horn", 3), ("volley", 3), ("crash", 3), ("shout", 3) })
                clips[name] = Enumerable.Range(1, n).Select(i => Clip(name + i)).Where(c => c != null).ToArray();
            foreach ((string name, float most) in new[] { ("loop_melee", .75f), ("loop_voices", .55f), ("loop_hooves", .8f), ("loop_march", .5f), ("air_wind", .3f), ("air_river", .35f) })
            {
                var l = new Loop { Source = Source(on, true), Most = most };
                l.Source.clip = Clip(name);
                l.Source.volume = 0;
                loops[name] = l;
            }
            music = Source(on, true);
            music.volume = 0;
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

        private void Play(AudioClip clip, float volume, float pan, float pitch)
        {
            if (clip == null || volume < .01f) return;
            AudioSource s = pool[next = (next + 1) % Voices];
            s.clip = clip; s.volume = volume; s.panStereo = pan; s.pitch = pitch;
            s.Play();
        }

        /// <summary>在戰場上某一點發出聲音。gap 是同一種聲音至少隔幾秒，太密就只播一部分。</summary>
        private void At(string kind, double sx, double sz, float volume, float gap)
        {
            float t = Time.unscaledTime, near = (float)Hearing.Near(x, z, d, sx, sz);
            if (last.TryGetValue(kind, out float then) && t - then < gap || clips[kind].Length == 0 || near < .03f) return;
            last[kind] = t;
            float pan = Mathf.Clamp((right.x * (float)(sx - x) - right.z * (float)(sz - z)) / Mathf.Max(20, (float)d * .8f), -.8f, .8f);
            Play(clips[kind][random.Next(clips[kind].Length)], volume * Mathf.Sqrt(near), pan, .92f + (float)random.NextDouble() * .16f);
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
                    case EventKind.Shot: At("volley", e.X, e.Z, .5f, .3f); break;
                    case EventKind.Hit: if (e.Arrow != null) At("arrow", e.X, e.Z, .4f, .07f); else At("clash", e.X, e.Z, .35f, .09f); break;
                    case EventKind.Parry: At("clash", e.X, e.Z, .45f, .08f); break;
                    case EventKind.Block: At("shield", e.X, e.Z, .5f, .07f); break;
                    case EventKind.Crash: At("crash", e.X, e.Z, .9f, .22f); break;
                    case EventKind.Death: if (e.U.T.Cav) At("horse", e.X, e.Z, .4f, .5f); else At("die", e.X, e.Z, .4f, .16f); break;
                }
            }
        }

        /// <summary>每幀：持續聲音的大小、衝鋒的吶喊、音樂換曲。</summary>
        public void Update(Battle w, Phase phase, bool paused, float dt)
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
            else foreach (Loop l in loops.Values) l.Want = 0;
            Want("air_wind", paused ? .3 : 1);
            Want("air_river", w.Map.HasRiver ? Hearing.Near(0, z, d, 0, 0) * (paused ? .3 : 1) : 0);
            foreach (Loop l in loops.Values) Fade(l.Source, On ? l.Want * l.Most : 0, dt * 1.6f);
            Tune(w, phase, dt);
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

        /// <summary>選單放一首，交戰後才起戰鼓；接戰前只有風聲和腳步聲。</summary>
        private void Tune(Battle w, Phase phase, float dt)
        {
            string want = null;
            if (phase == Phase.Title || phase == Phase.Map) { want = "music_menu"; song = null; }
            else if (phase == Phase.Play && w.Won == null)
            {
                if (song == null && w.Units.Count(u => u.Busy > 4) > 1) song = random.Next(2) == 0 ? "music_battle1" : "music_battle2";
                want = song;
            }
            if (!Music) want = null;
            if (want != tune)
            {
                music.volume = Mathf.MoveTowards(music.volume, 0, dt * .4f);
                if (music.volume > .002f) return;
                music.Stop();
                music.clip = want == null ? null : Clip(want);
                tune = want;
            }
            if (tune != null) Fade(music, tune == "music_menu" ? .5f : .38f, dt * .25f);
        }

        /// <summary>新的一場：忘掉上一場誰喊過。</summary>
        public void Reset() { charging.Clear(); song = null; }
    }
}
