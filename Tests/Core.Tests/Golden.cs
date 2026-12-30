using System;
using System.IO;
using System.Text.Json;

namespace Zhanguo.Tests
{
    /// <summary>網頁版規則算出來的對照資料，由 tools/golden.js 產生。</summary>
    internal static class Golden
    {
        public static readonly JsonElement Data = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden.json"))).RootElement;

    }

    /// <summary>和 tools/golden.js 相同的亂數序列。</summary>
    internal sealed class Dice
    {
        public long Seed;
        public Dice(long seed) { Seed = seed; }
        public double Next() => (Seed = Seed * 16807 % 2147483647) / 2147483647.0;
    }
}
