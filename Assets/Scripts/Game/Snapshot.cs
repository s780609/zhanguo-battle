using UnityEngine;

namespace Zhanguo.Game
{
    /// <summary>掛在攝影機上，需要時把下一幀的戰場（不含介面）存成一張圖，換場時疊在新的畫面上慢慢淡掉。</summary>
    internal sealed class Snapshot : MonoBehaviour
    {
        public RenderTexture Picture { get; private set; }
        /// <summary>拍好了。</summary>
        public bool Taken { get; private set; }

        /// <summary>平常關著，免得每一幀都多複製一次畫面。</summary>
        public void Ask() { if (!enabled) { Taken = false; enabled = true; } }

        public void Forget() { Taken = false; enabled = false; }

        private void OnRenderImage(RenderTexture from, RenderTexture to)
        {
            int w = from != null ? from.width : Screen.width, h = from != null ? from.height : Screen.height;
            if (Picture == null || Picture.width != w || Picture.height != h)
            {
                if (Picture != null) { Picture.Release(); Destroy(Picture); }
                Picture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "Snapshot" };
            }
            Graphics.Blit(from, Picture);
            Graphics.Blit(from, to);
            Taken = true;
            enabled = false;
        }
    }
}
