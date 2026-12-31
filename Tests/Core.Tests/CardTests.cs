using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Zhanguo.Art;
using Zhanguo.Core;

namespace Zhanguo.Tests
{
    public class CardTests
    {
        private static byte[] Read(string name)
        {
            for (string d = TestContext.CurrentContext.TestDirectory; d != null; d = Path.GetDirectoryName(d))
            {
                string art = Path.Combine(d, "Assets/Resources/Art");
                if (Directory.Exists(art)) return File.Exists(Path.Combine(art, name + ".bytes")) ? File.ReadAllBytes(Path.Combine(art, name + ".bytes")) : null;
            }
            throw new DirectoryNotFoundException();
        }

        [Test]
        public void Every_unit_of_every_state_has_its_own_portrait()
        {
            var seen = new HashSet<(int, int)> { CardSheet.Silk, CardSheet.Frame, CardSheet.Chosen };
            foreach (string s in States.Order)
                foreach (string t in Army.Roster(s).Append(CardSheet.General))
                    Assert.That(seen.Add(CardSheet.Portrait(s, t)), $"{s} {t} 和別張重疊");
            Assert.That(seen.All(p => p.Item1 >= 0 && p.Item2 >= 0 && p.Item1 + CardSheet.Wide <= CardSheet.Size && p.Item2 + CardSheet.High <= CardSheet.Size));
        }

        /// <summary>換了士兵模型卻忘了重算肖像，卡片就會和戰場上的人不一樣。</summary>
        [Test]
        public void Portraits_were_drawn_from_the_current_models()
        {
            byte[] png = Read("cards");
            Assert.That(png, Is.Not.Null);
            Assert.That(png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19], Is.EqualTo(CardSheet.Size));
            Assert.That(Encoding.ASCII.GetString(png, 0, 200), Does.Contain("models\0" + CardSheet.Stamp(Read)), "士兵模型換過了，請重跑 dotnet run -c Release --project tools/cards");
        }

        /// <summary>擠在一起的小旗最多往上疊兩層，不能像塔一樣擋住戰場。</summary>
        [Test]
        public void Crowded_flags_do_not_pile_up_into_a_tower()
        {
            (double, double)[] at = Enumerable.Range(0, 12).Select(i => (500.0 + i, 400.0 + i * 2)).ToArray();
            Assert.That(Spread.Up(at, 30, 24).Max(), Is.GreaterThan(200), "不設上限會疊很高");
            Assert.That(Spread.Up(at, 30, 24, 48).Max(), Is.LessThanOrEqualTo(48));
            Assert.That(Spread.Up(new[] { (0.0, 0.0), (5.0, 0.0) }, 30, 24, 48).Max(), Is.EqualTo(24).Within(.01), "兩面還是要分開");
        }
    }
}
