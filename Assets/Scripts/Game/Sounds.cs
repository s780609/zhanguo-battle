using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zhanguo.Game
{
    /// <summary>音效全部用算的：放箭的呼嘯、兵器碰撞、戰鼓。</summary>
    internal sealed class Sounds
    {
        private const int Rate = 44100;
        public bool On = true;

        private readonly AudioSource source;
        private readonly AudioClip volley, drum;
        private readonly AudioClip[] clash = new AudioClip[5];
        private readonly List<float> beats = new List<float>();
        private readonly System.Random random = new System.Random(5);
        private float lastClash;

        public Sounds(GameObject on)
        {
            source = on.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            volley = Hiss("Volley", 1900, .8, .35);
            for (int i = 0; i < clash.Length; i++) clash[i] = Hiss("Clash", 3600 + i * 550, 5, .09);
            drum = Drum();
        }

        /// <summary>雜訊過帶通濾波，頻率往下掃。</summary>
        private AudioClip Hiss(string name, double from, double q, double seconds)
        {
            var d = new float[(int)(Rate * seconds)];
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            for (int i = 0; i < d.Length; i++)
            {
                double t = i / (double)d.Length, w = 2 * Math.PI * from * Math.Pow(.45, t) / Rate, a = Math.Sin(w) / (2 * q), a0 = 1 + a, x = random.NextDouble() * 2 - 1;
                double y = (a * x - a * x2 + 2 * Math.Cos(w) * y1 - (1 - a) * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                d[i] = (float)(y * Math.Pow(.003, t));
            }
            return Clip(name, d);
        }

        private static AudioClip Drum()
        {
            var d = new float[(int)(Rate * .6)];
            double phase = 0;
            for (int i = 0; i < d.Length; i++)
            {
                double t = i / (double)Rate;
                phase += 2 * Math.PI * 105 * Math.Pow(.4, Math.Min(1, t / .3)) / Rate;
                d[i] = (float)(Math.Sin(phase) * .7 * Math.Pow(.0014, Math.Min(1, t / .55)));
            }
            return Clip("Drum", d);
        }

        private static AudioClip Clip(string name, float[] d)
        {
            AudioClip c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        public void Drums(int n)
        {
            for (int i = 0; i < n; i++) beats.Add(Time.unscaledTime + i * .42f);
        }

        public void Fight(int shots, int hits)
        {
            if (!On) return;
            if (shots > 0) source.PlayOneShot(volley, Mathf.Min(.35f, .05f + shots * .02f));
            if (hits == 0 || Time.unscaledTime - lastClash < .09f) return;
            lastClash = Time.unscaledTime;
            source.PlayOneShot(clash[random.Next(clash.Length)], .16f);
        }

        public void Update()
        {
            for (int i = beats.Count - 1; i >= 0; i--)
            {
                if (beats[i] > Time.unscaledTime) continue;
                beats.RemoveAt(i);
                if (On) source.PlayOneShot(drum);
            }
        }
    }
}
