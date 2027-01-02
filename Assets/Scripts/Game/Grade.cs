using UnityEngine;

namespace Zhanguo.Game
{
    /// <summary>掛在攝影機上的最後一道調色：亮處微微發光、暗處偏冷、亮處偏暖、四角略暗。只用在戰場，低畫質關掉。</summary>
    internal sealed class Grade : MonoBehaviour
    {
        private static readonly int Dir = Shader.PropertyToID("_Dir"), Bloom = Shader.PropertyToID("_Bloom");
        private Material how;

        private void Awake() => how = Kit.Load("Grade");

        private void OnRenderImage(RenderTexture from, RenderTexture to)
        {
            int w = Mathf.Max(1, from.width / 4), h = Mathf.Max(1, from.height / 4);
            RenderTexture a = RenderTexture.GetTemporary(w, h, 0, from.format), b = RenderTexture.GetTemporary(w / 2 + 1, h / 2 + 1, 0, from.format), c = RenderTexture.GetTemporary(w / 2 + 1, h / 2 + 1, 0, from.format);
            a.filterMode = b.filterMode = c.filterMode = FilterMode.Bilinear;
            Graphics.Blit(from, a, how, 0);
            Graphics.Blit(a, b);
            for (int i = 1; i <= 2; i++)
            {
                how.SetVector(Dir, new Vector4(i * 1.3f / b.width, 0));
                Graphics.Blit(b, c, how, 1);
                how.SetVector(Dir, new Vector4(0, i * 1.3f / b.height));
                Graphics.Blit(c, b, how, 1);
            }
            how.SetTexture(Bloom, b);
            Graphics.Blit(from, to, how, 2);
            RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b); RenderTexture.ReleaseTemporary(c);
        }
    }
}
