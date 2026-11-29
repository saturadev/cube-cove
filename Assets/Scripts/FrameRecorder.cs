#if UNITY_EDITOR && SATURA_SPACE
using System.Collections;
using System.IO;
using UnityEngine;

namespace Cove
{
    /// Editor-only filming: renders the game camera (UI included) to numbered JPGs at a fixed
    /// capture frame rate, so the clip is smooth however slow the editor is.
    public class FrameRecorder : MonoBehaviour
    {
        public static FrameRecorder Current;
        public string dir; public int frames; public bool on;
        RenderTexture rt; Texture2D tex; Canvas canvas; RenderMode oldMode;

        public static void Begin(string dir, int fps, int w, int h)
        {
            if (Current) End();
            Directory.CreateDirectory(dir);
            foreach (var f in Directory.GetFiles(dir, "*.jpg")) File.Delete(f);
            var go = new GameObject("FrameRecorder");
            var r = go.AddComponent<FrameRecorder>();
            r.dir = dir; r.on = true;
            r.rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            r.tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            r.canvas = Game.I ? Game.I.GetComponentInChildren<Canvas>() : null;
            if (r.canvas == null) r.canvas = FindFirstObjectByType<Canvas>();
            Time.captureFramerate = fps;
            Current = r;
            r.StartCoroutine(r.Loop());
        }

        public static int End()
        {
            if (!Current) return 0;
            var r = Current; r.on = false; Current = null;
            Time.captureFramerate = 0;
            int n = r.frames;
            Destroy(r.gameObject);
            return n;
        }

        IEnumerator Loop()
        {
            while (on)
            {
                yield return new WaitForEndOfFrame();
                if (!on) break;
                var cam = Game.I.cam;
                var oldT = cam.targetTexture;
                if (canvas) { oldMode = canvas.renderMode; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.6f; }
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = oldT;
                if (canvas) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply(false);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, frames.ToString("D5") + ".jpg"), tex.EncodeToJPG(93));
                frames++;
            }
        }

        void OnDestroy()
        {
            if (rt) rt.Release();
            if (Time.captureFramerate != 0 && Current == null) Time.captureFramerate = 0;
        }
    }
}
#endif
