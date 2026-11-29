using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Cove
{
    public enum GameState { Title, Day, Tide, Over }
    public enum BT { Sand, Grass, Dirt, Stone, Wood }
    public enum FK { None, Tree, Palm, Rock, Hut, Log, Pebble, Sapling, Chest }

    public class Block { public BT type; public int hp = 2; public Transform t; public float pop, fall; }
    public class Feature { public FK kind; public int x, z, hp, maxHp; public Transform t; public float shake, age = 0f, pop; public Transform[] vill; public bool lost; }
    public class Tag : MonoBehaviour { public int x, z; public Feature f; }
    class Bit { public Transform t; public Vector3 v, w; public float life, max, s; public float floor; }
    class Ring { public Transform t; public Material m; public float life, max, size; public Color c; }
    class Floater { public TextMeshPro tm; public float life; public Vector3 p; }
    class Flyer { public Transform t; public Vector3 from, ctrl; public float life, dur; public int kind; }
    class Doomed { public Transform t; public float age; public int mode; public Vector3 axis, start, drift; }
    class BotStep { public Vector3 world; public bool down; public float wait; public bool screenFixed; public Vector2 screen; }

    /// Builds the whole game at start and runs it: a tiny cube island with a growing village and a rogue wave every round.
    /// Chop trees and rocks for blocks, pick a block, drag to build breakwaters, keep the huts dry.
    public class Game : MonoBehaviour
    {
        [SerializeField] Shader litShader, waterShader, fxShader, skyShader;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] Material fontOutline;
        [SerializeField] AudioClip music;

        public static Game I;
        public static float clock;
        public static float simSpeed = 1f;
        public const int N = 13, C = 6, MaxH = 9;
        public const float SEA = 0.5f;
        public float Wvis => SEA;

        public GameState state = GameState.Title;
        public int wave, best, wood, stone, placedTotal, choppedTotal, saved, seed = 7;
        public BT? tool = null;
        public float dayT, dayLen, waveT, overT;
        public readonly List<Block>[,] cols = new List<Block>[N, N];
        public readonly Feature[,] feat = new Feature[N, N];
        public bool[,] sea = new bool[N, N];
        public float[,] pred = new float[N, N];
        float[,] surge = new float[N, N], shown = new float[N, N]; int[,] parent = new int[N, N];
        bool[,] splashed = new bool[N, N];
        public readonly List<Feature> huts = new List<Feature>();
        public Vector2Int dir = new Vector2Int(-1, 0), dir2 = Vector2Int.zero;
        public float H;
        public bool bot, botCursor = true, botSkip = true;
        public Camera cam;
        Sfx sfx;
        Material lit, waterMat, ghostMat, fxAdd, fxAlpha;
        readonly Dictionary<int, Mesh[]> bmesh = new Dictionary<int, Mesh[]>();
        Mesh crackedMesh;
        Transform world, blocksRoot, featRoot, fxRoot;
        Mesh waterMesh, ghostMesh; Transform waterT, ghostT;
        Transform crest, crest2; TextMeshPro crestLbl;
        public float yaw = 35f; float shake, zoomR = 6f; bool predDirty = true, waveDone, impacted;
        readonly List<TextMeshPro> warnMarks = new List<TextMeshPro>();
        System.Random rng = new System.Random(7);
        int lostThisWave;

        // fx pools
        readonly List<Bit> bits = new List<Bit>(); readonly List<Ring> rings = new List<Ring>();
        readonly List<Floater> floaters = new List<Floater>(); readonly List<Flyer> flyers = new List<Flyer>();
        readonly List<Doomed> doomed = new List<Doomed>();
        readonly Dictionary<Color32, Mesh> bitMeshes = new Dictionary<Color32, Mesh>();

        // input
        enum Mode { None, Chop, Build, Rotate }
        Mode mode; Feature chopTarget; float chopTimer; Vector2Int lastCell; float strokeY; readonly HashSet<int> stroke = new HashSet<int>();
        int combo; float lastX; bool wasDown, deniedThisStroke;
        // bot
        readonly Queue<BotStep> botQ = new Queue<BotStep>(); float botWait; Vector2 vpos; bool vdown; public float botPace = 1f;

        // UI
        Canvas canvas; CanvasScaler scaler; RectTransform uiRoot;
        TextMeshProUGUI tideLbl, bestLbl, timerLbl, hutLbl, hintLbl, bannerLbl, woodCnt, stoneCnt, titleLbl, subLbl, tapLbl, overTitle, overBody, overTap, tideBtnLbl, woodCap, stoneCap;
        Image timerFill, woodBtn, stoneBtn, tideBtn, cursorImg, cursorRing, overPanel, dim, woodGlow, stoneGlow;
        RectTransform woodIcon, stoneIcon, titleGroup, overGroup, bannerRt;
        float woodPunch, stonePunch, bannerT = 99f, hintT; string hintKey = "";
        int shownWood, shownStone; float lastTick;
        bool everChopped, everBuilt, everSelected;

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        static readonly Color cSand = Hex("#f2d79b"), cSandS = Hex("#e0bf7d"), cGrass = Hex("#62c443"), cGrassS = Hex("#8a6a3e"),
            cDirt = Hex("#8a6a3e"), cStone = Hex("#7f8896"), cStoneT = Hex("#9ba4b2"), cWood = Hex("#c98a4b"), cWoodT = Hex("#ddaa6b"),
            cCrack = Hex("#8f5a2e"), cLeaf = Hex("#3fbf52"), cLeaf2 = Hex("#2ea345"), cTrunk = Hex("#8b5a2b"), cPalm = Hex("#5fd35a");

        void Awake()
        {
            I = this;
            Application.targetFrameRate = 60;
            best = PlayerPrefs.GetInt("cove_best", 0);
            lit = new Material(litShader);
            waterMat = new Material(waterShader);
            var ws = Resources.Load<Shader>("CoveWave"); if (ws == null) ws = Shader.Find("Cove/Wave");
            waveMat = new Material(ws != null ? ws : litShader);
            ghostMat = new Material(fxShader);
            ghostMat.SetColor("_Color", new Color(0.75f, 0.95f, 1f, 0.35f)); ghostMat.SetFloat("_UseVC", 0); ghostMat.SetFloat("_Soft", 0);
            ghostMat.SetFloat("_Src", (float)BlendMode.SrcAlpha); ghostMat.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); ghostMat.renderQueue = 3010;
            fxAdd = new Material(fxShader); fxAdd.SetFloat("_Add", 1); fxAdd.SetFloat("_Src", (float)BlendMode.One); fxAdd.SetFloat("_Dst", (float)BlendMode.One);
            fxAlpha = new Material(fxShader); fxAlpha.SetFloat("_Src", (float)BlendMode.SrcAlpha); fxAlpha.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha);
            UIKit.Font = font; UIKit.Outline = fontOutline;
            BuildEnvironment();
            BuildUI();
            sfx = gameObject.AddComponent<Sfx>(); sfx.Init(music);
            NewIsland(seed);
            ShowTitle(true);
        }

        // ---------------------------------------------------------------- meshes
        Mesh[] BlockMeshes(BT t)
        {
            int k = (int)t;
            if (bmesh.TryGetValue(k, out var arr)) return arr;
            arr = new Mesh[3];
            for (int i = 0; i < 3; i++)
            {
                float j = (i - 1) * 0.035f;
                Color top, side;
                switch (t)
                {
                    case BT.Sand: top = cSand; side = cSandS; break;
                    case BT.Grass: top = cGrass; side = cGrassS; break;
                    case BT.Dirt: top = cDirt; side = cDirt * 0.92f; break;
                    case BT.Stone: top = cStoneT; side = cStone; break;
                    default: top = cWoodT; side = cWood; break;
                }
                top = Tint(top, j); side = Tint(side, j);
                arr[i] = ColorCube(top, side, t == BT.Grass, t == BT.Wood);
            }
            bmesh[k] = arr;
            return arr;
        }

        static Color Tint(Color c, float j) => new Color(Mathf.Clamp01(c.r + j), Mathf.Clamp01(c.g + j), Mathf.Clamp01(c.b + j * 0.8f), 1);

        Mesh ColorCube(Color top, Color side, bool grassLip, bool planks)
        {
            var src = MeshKit.Block;
            var m = Object.Instantiate(src);
            var v = src.vertices; var n = src.normals;
            var c = new Color[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Color col = n[i].y > 0.6f ? top : side;
                if (grassLip && n[i].y <= 0.6f && v[i].y > 0.28f) col = Color.Lerp(top, side, 0.25f);
                if (planks && n[i].y <= 0.6f) { float b = Mathf.Abs(v[i].y) < 0.08f ? 0.82f : 1f; col *= b; col.a = 1; }
                c[i] = col.linear;
            }
            m.colors = c;
            return m;
        }

        // merged voxel models with vertex colour
        class VB
        {
            public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Color> c = new List<Color>(); public readonly List<int> t = new List<int>();
            public void Box(Vector3 center, Vector3 size, Color col, Color? topCol = null, Quaternion? rot = null)
            {
                var src = MeshKit.Block; var sv = src.vertices; var sn = src.normals; var st = src.triangles;
                var q = rot ?? Quaternion.identity;
                int b = v.Count;
                for (int i = 0; i < sv.Length; i++)
                {
                    v.Add(center + q * Vector3.Scale(sv[i], size));
                    var nn = q * new Vector3(sn[i].x / size.x, sn[i].y / size.y, sn[i].z / size.z).normalized;
                    n.Add(nn);
                    c.Add((topCol.HasValue && sn[i].y > 0.6f ? topCol.Value : col).linear);
                }
                for (int i = 0; i < st.Length; i++) t.Add(b + st[i]);
            }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
                return m;
            }
        }

        GameObject MeshObj(string name, Transform parent, Mesh mesh, Material mat, Vector3 lpos, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lpos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true;
            return go;
        }

        Mesh BitMesh(Color c)
        {
            Color32 k = c;
            if (bitMeshes.TryGetValue(k, out var m)) return m;
            var vb = new VB(); vb.Box(Vector3.zero, Vector3.one, c);
            m = vb.Build("bit"); bitMeshes[k] = m; return m;
        }

        // ---------------------------------------------------------------- environment
        void BuildEnvironment()
        {
            world = new GameObject("World").transform;
            blocksRoot = new GameObject("Blocks").transform; blocksRoot.SetParent(world, false);
            featRoot = new GameObject("Features").transform; featRoot.SetParent(world, false);
            fxRoot = new GameObject("Fx").transform; fxRoot.SetParent(world, false);

            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 38f; cam.nearClipPlane = 0.3f; cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("#8fd8ff");
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true; ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.AddComponent<AudioListener>();
            // sky backdrop
            var sky = new Material(skyShader);
            sky.SetColor("_Top", Hex("#3fa7f5")); sky.SetColor("_Mid", Hex("#8fd6ff")); sky.SetColor("_Horizon", Hex("#e9f8ff")); sky.SetColor("_Sun", Hex("#fff4d6"));
            sky.SetVector("_SunPos", new Vector4(0.78f, 0.82f, 0, 0));
            var skyGo = MeshObj("Sky", camGo.transform, MeshKit.Quad, sky, new Vector3(0, 0, 240f), false);
            skyGo.transform.localScale = new Vector3(600, 400, 1);
            skyGo.GetComponent<MeshRenderer>().receiveShadows = false;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = Hex("#fff1dc"); sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(52f, -40f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#bfe6ff"); RenderSettings.ambientEquatorColor = Hex("#a9d6e8"); RenderSettings.ambientGroundColor = Hex("#9b8a6a");
            RenderSettings.ambientIntensity = 0.85f;
            // post: tonemapping, a little contrast and saturation, soft bloom
            var vol = new GameObject("Post").AddComponent<Volume>(); vol.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var ca = prof.Add<ColorAdjustments>(true); ca.saturation.Override(22f); ca.contrast.Override(14f); ca.postExposure.Override(0.1f);
            var bl = prof.Add<Bloom>(true); bl.threshold.Override(1.05f); bl.intensity.Override(0.35f); bl.scatter.Override(0.6f);
            var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.18f); vg.smoothness.Override(0.5f);
            vol.profile = prof;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Hex("#cdefff");
            RenderSettings.fogStartDistance = 110f; RenderSettings.fogEndDistance = 240f;

            // seabed: grid floor at 0, outer floor deeper
            var bed = new VB();
            bed.Box(new Vector3(0, -0.25f, 0), new Vector3(N, 0.5f, N), Hex("#e3c88e"));
            bed.Box(new Vector3(0, -2.2f, 0), new Vector3(300, 1f, 300), Hex("#c9b07a"));
            MeshObj("Seabed", world, bed.Build("seabed"), lit, Vector3.zero, false);

            waterMesh = new Mesh { name = "Water", indexFormat = IndexFormat.UInt32 }; waterMesh.MarkDynamic();
            var wgo = MeshObj("Water", world, waterMesh, waterMat, Vector3.zero, false); waterT = wgo.transform;
            wgo.GetComponent<MeshRenderer>().receiveShadows = true;
            ghostMesh = new Mesh { name = "Ghost", indexFormat = IndexFormat.UInt32 }; ghostMesh.MarkDynamic();
            var ggo = MeshObj("NextTide", world, ghostMesh, ghostMat, Vector3.zero, false); ghostT = ggo.transform;

            // distant islets for depth
            var far = new VB();
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + 0.4f, d = 38f + (i % 3) * 9f;
                var p = new Vector3(Mathf.Cos(a) * d, -0.6f, Mathf.Sin(a) * d);
                float s = 3f + (i % 2) * 2f;
                far.Box(p, new Vector3(s * 1.6f, 1.6f, s * 1.3f), cSand);
                far.Box(p + new Vector3(0.3f, 1.1f, 0), new Vector3(s, 1.2f, s * 0.8f), cGrass, cGrass);
                far.Box(p + new Vector3(-0.5f, 2.6f, 0.2f), new Vector3(0.4f, 2f, 0.4f), cTrunk);
                far.Box(p + new Vector3(-0.5f, 3.8f, 0.2f), new Vector3(1.6f, 1.2f, 1.6f), cLeaf);
            }
            MeshObj("FarIslets", world, far.Build("far"), lit, Vector3.zero, false);
            BuildSpray();
        }

        // ---------------------------------------------------------------- island
        public static Vector3 CellPos(int x, int z, float y) => new Vector3(x - C, y, z - C);
        public int Top(int x, int z) => cols[x, z].Count;
        static bool In(int x, int z) => x >= 0 && z >= 0 && x < N && z < N;

        public void NewIsland(int s)
        {
            seed = s; rng = new System.Random(s);
            for (int i = blocksRoot.childCount - 1; i >= 0; i--) Destroy(blocksRoot.GetChild(i).gameObject);
            for (int i = featRoot.childCount - 1; i >= 0; i--) Destroy(featRoot.GetChild(i).gameObject);
            foreach (var d in doomed) if (d.t) Destroy(d.t.gameObject);
            doomed.Clear();
            float ox = (float)rng.NextDouble() * 50f, oz = (float)rng.NextDouble() * 50f;
            for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                cols[x, z] = new List<Block>(); feat[x, z] = null;
                float dx = x - C, dz = z - C;
                float r = Mathf.Sqrt(dx * dx + dz * dz) + (Mathf.PerlinNoise(x * 0.42f + ox, z * 0.42f + oz) - 0.5f) * 1.6f;
                int h = r < 1.9f ? 3 : r < 3.5f ? 2 : r < 5.4f ? 1 : 0;
                if (x == 0 || z == 0 || x == N - 1 || z == N - 1) h = 0;
                if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) <= 1) h = 3;
                for (int y = 0; y < h; y++)
                {
                    BT t = y == h - 1 ? (h == 1 ? BT.Sand : BT.Grass) : (h == 1 ? BT.Sand : (y == 0 ? BT.Sand : BT.Dirt));
                    AddBlock(x, z, t, false);
                }
            }
            huts.Clear();
            AddHut(C, C);
            // trees, palms, rocks
            var cells = new List<Vector2Int>();
            for (int x = 1; x < N - 1; x++) for (int z = 1; z < N - 1; z++)
                if (Top(x, z) >= 1 && Mathf.Max(Mathf.Abs(x - C), Mathf.Abs(z - C)) >= 2) cells.Add(new Vector2Int(x, z));
            Shuffle(cells);
            int trees = 0, palms = 0, rocks = 0;
            foreach (var c in cells)
            {
                if (feat[c.x, c.y] != null || NearFeature(c.x, c.y)) continue;
                int h = Top(c.x, c.y);
                if (h == 1 && palms < 4) { AddFeature(c.x, c.y, FK.Palm); palms++; }
                else if (h >= 2 && trees < 6) { AddFeature(c.x, c.y, FK.Tree); trees++; }
                else if (rocks < 4) { AddFeature(c.x, c.y, FK.Rock); rocks++; }
            }
            int logs = 0;
            foreach (var c in cells) { if (logs >= 2) break; if (feat[c.x, c.y] == null && Top(c.x, c.y) == 1) { AddFeature(c.x, c.y, FK.Log); logs++; } }
            // a second hut on lower ground near the edge: the first wave comes for it
            var lows = new List<Vector2Int>();
            for (int x = 2; x < N - 2; x++) for (int z = 2; z < N - 2; z++)
            {
                int d = Mathf.Max(Mathf.Abs(x - C), Mathf.Abs(z - C));
                if (Top(x, z) == 2 && d >= 2 && d <= 3 && feat[x, z] == null) lows.Add(new Vector2Int(x, z));
            }
            Shuffle(lows);
            if (lows.Count > 0) AddHut(lows[0].x, lows[0].y);
            wave = 0; saved = 0;
            Sea();
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) { surge[x, z] = 0; shown[x, z] = 0; arrT[x, z] = NoArrival; }
            PickWave();
            predDirty = true;
            BuildWaterMesh();
        }

        bool NearFeature(int x, int z)
        {
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
            { int ax = x + dx, az = z + dz; if (In(ax, az) && feat[ax, az] != null && (dx != 0 || dz != 0) && rng.NextDouble() < 0.7) return true; }
            return false;
        }

        void Shuffle<T>(List<T> l) { for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); } }

        Block AddBlock(int x, int z, BT t, bool anim)
        {
            var b = new Block { type = t };
            int y = cols[x, z].Count;
            var meshes = BlockMeshes(t);
            var go = MeshObj("b", blocksRoot, meshes[(x * 7 + z * 13 + y * 5) % 3], lit, CellPos(x, z, y + 0.5f));
            go.transform.localScale = Vector3.one * 0.995f;
            var bc = go.AddComponent<BoxCollider>(); bc.size = Vector3.one;
            var tag = go.AddComponent<Tag>(); tag.x = x; tag.z = z;
            b.t = go.transform;
            if (anim) { b.pop = 1f; b.fall = 1.6f; }
            cols[x, z].Add(b);
            // feature on top moves up
            var f = feat[x, z]; if (f != null) f.t.localPosition = CellPos(x, z, cols[x, z].Count);
            return b;
        }

        void RemoveBlock(int x, int z, int y, bool fx)
        {
            var col = cols[x, z]; var b = col[y];
            if (fx) { Bits(b.t.position, b.type == BT.Stone ? cStone : cWood, 10, 4f); sfx.Crumble(); }
            Destroy(b.t.gameObject);
            col.RemoveAt(y);
            for (int i = y; i < col.Count; i++) { col[i].fall += 1f; col[i].t.localPosition = CellPos(x, z, i + 0.5f + col[i].fall); }
            predDirty = true;
        }

        Feature AddFeature(int x, int z, FK k)
        {
            var f = new Feature { kind = k, x = x, z = z, vill = new Transform[2] };
            var go = new GameObject(k.ToString()); go.transform.SetParent(featRoot, false);
            go.transform.localPosition = CellPos(x, z, Top(x, z));
            f.t = go.transform;
            var vb = new VB();
            float jx = ((x * 31 + z * 17) % 7 - 3) * 0.03f;
            switch (k)
            {
                case FK.Tree:
                    f.hp = f.maxHp = 3;
                    vb.Box(new Vector3(0, 0.45f, 0), new Vector3(0.34f, 0.9f, 0.34f), cTrunk);
                    vb.Box(new Vector3(0, 1.25f, 0), new Vector3(0.95f, 0.7f, 0.95f), cLeaf, Tint(cLeaf, 0.06f));
                    vb.Box(new Vector3(0.1f + jx, 1.75f, -0.05f), new Vector3(0.6f, 0.45f, 0.6f), cLeaf2, Tint(cLeaf, 0.08f));
                    vb.Box(new Vector3(-0.32f, 1.05f, 0.25f), new Vector3(0.35f, 0.35f, 0.35f), cLeaf2);
                    break;
                case FK.Palm:
                    f.hp = f.maxHp = 3;
                    for (int i = 0; i < 4; i++) vb.Box(new Vector3(i * 0.06f, 0.2f + i * 0.36f, 0), new Vector3(0.24f, 0.36f, 0.24f), i % 2 == 0 ? cTrunk : Tint(cTrunk, 0.08f));
                    for (int i = 0; i < 4; i++)
                    {
                        var q = Quaternion.Euler(0, i * 90f + 45f, 0);
                        vb.Box(new Vector3(0.18f, 1.6f, 0) + q * new Vector3(0, 0, 0.42f), new Vector3(0.26f, 0.1f, 0.8f), cPalm, null, q * Quaternion.Euler(12f, 0, 0));
                    }
                    vb.Box(new Vector3(0.18f, 1.62f, 0), new Vector3(0.3f, 0.2f, 0.3f), cPalm);
                    vb.Box(new Vector3(0.2f, 1.45f, 0.12f), new Vector3(0.14f, 0.14f, 0.14f), Hex("#7a4a22"));
                    break;
                case FK.Rock:
                    f.hp = f.maxHp = 2;
                    vb.Box(new Vector3(0, 0.3f, 0), new Vector3(0.75f, 0.6f, 0.7f), cStone, cStoneT, Quaternion.Euler(0, 20f, 0));
                    vb.Box(new Vector3(0.22f, 0.65f, 0.05f), new Vector3(0.4f, 0.35f, 0.4f), Tint(cStone, -0.05f), cStoneT, Quaternion.Euler(0, -15f, 8f));
                    vb.Box(new Vector3(-0.3f, 0.18f, -0.25f), new Vector3(0.3f, 0.3f, 0.3f), Tint(cStone, 0.03f), cStoneT);
                    break;
                case FK.Log:
                    f.hp = f.maxHp = 1;
                    vb.Box(new Vector3(0, 0.16f, 0), new Vector3(0.8f, 0.3f, 0.3f), Hex("#9b6a3a"), null, Quaternion.Euler(0, 30f + jx * 300f, 0));
                    vb.Box(new Vector3(0.05f, 0.2f, 0.1f), new Vector3(0.5f, 0.26f, 0.26f), Hex("#b57d45"), null, Quaternion.Euler(0, -40f, 0));
                    break;
                case FK.Pebble:
                    f.hp = f.maxHp = 1;
                    vb.Box(new Vector3(0, 0.18f, 0), new Vector3(0.42f, 0.36f, 0.4f), cStone, cStoneT, Quaternion.Euler(0, 25f, 0));
                    vb.Box(new Vector3(0.22f, 0.12f, 0.15f), new Vector3(0.24f, 0.24f, 0.24f), Tint(cStone, -0.05f), cStoneT);
                    break;
                case FK.Chest:
                    f.hp = f.maxHp = 1;
                    vb.Box(new Vector3(0, 0.18f, 0), new Vector3(0.6f, 0.36f, 0.42f), Hex("#a0612d"));
                    vb.Box(new Vector3(0, 0.4f, 0), new Vector3(0.62f, 0.14f, 0.44f), Hex("#c07a3a"), Hex("#d48d48"));
                    vb.Box(new Vector3(0, 0.2f, -0.215f), new Vector3(0.12f, 0.16f, 0.03f), Hex("#ffd23f"));
                    vb.Box(new Vector3(-0.22f, 0.25f, 0), new Vector3(0.06f, 0.5f, 0.45f), Hex("#ffd23f"));
                    vb.Box(new Vector3(0.22f, 0.25f, 0), new Vector3(0.06f, 0.5f, 0.45f), Hex("#ffd23f"));
                    break;
                case FK.Sapling:
                    f.hp = f.maxHp = 1;
                    vb.Box(new Vector3(0, 0.18f, 0), new Vector3(0.1f, 0.36f, 0.1f), cTrunk);
                    vb.Box(new Vector3(0, 0.42f, 0), new Vector3(0.3f, 0.24f, 0.3f), cLeaf, Tint(cLeaf, 0.08f));
                    break;
                case FK.Hut:
                    f.hp = f.maxHp = 999;
                    vb.Box(new Vector3(0, 0.36f, 0.06f), new Vector3(0.78f, 0.72f, 0.7f), Hex("#fff1d6"));
                    vb.Box(new Vector3(0, 0.79f, 0.06f), new Vector3(0.98f, 0.2f, 0.9f), Hex("#ff5a4e"), Hex("#ff7466"));
                    vb.Box(new Vector3(0, 0.97f, 0.06f), new Vector3(0.72f, 0.2f, 0.66f), Hex("#ff5a4e"), Hex("#ff7466"));
                    vb.Box(new Vector3(0, 1.13f, 0.06f), new Vector3(0.4f, 0.16f, 0.36f), Hex("#ff5a4e"), Hex("#ff7466"));
                    vb.Box(new Vector3(0.25f, 1.12f, 0.25f), new Vector3(0.14f, 0.34f, 0.14f), Hex("#b0756b"));
                    vb.Box(new Vector3(0, 0.22f, -0.29f), new Vector3(0.22f, 0.42f, 0.04f), Hex("#8b5a2b"));
                    vb.Box(new Vector3(0.25f, 0.45f, -0.29f), new Vector3(0.16f, 0.16f, 0.03f), Hex("#7fd8ff"));
                    vb.Box(new Vector3(-0.25f, 0.45f, -0.29f), new Vector3(0.16f, 0.16f, 0.03f), Hex("#7fd8ff"));
                    vb.Box(new Vector3(0, 0.03f, 0.0f), new Vector3(0.96f, 0.06f, 0.96f), Hex("#c98a4b"));
                    break;
            }
            var vis = MeshObj("vis", go.transform, vb.Build(k.ToString()), lit, Vector3.zero);
            if (k != FK.Hut)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, k == FK.Tree || k == FK.Palm ? 0.9f : 0.3f, 0);
                bc.size = k == FK.Tree || k == FK.Palm ? new Vector3(0.95f, 1.9f, 0.95f) : new Vector3(0.95f, 0.8f, 0.95f);
                var tag = go.AddComponent<Tag>(); tag.x = x; tag.z = z; tag.f = f;
            }
            else
            {
                var bc = go.AddComponent<BoxCollider>(); bc.center = new Vector3(0, 0.6f, 0); bc.size = new Vector3(1, 1.2f, 1);
                var tag = go.AddComponent<Tag>(); tag.x = x; tag.z = z; tag.f = f;
                for (int i = 0; i < 2; i++)
                {
                    var vv = new VB();
                    var shirt = i == 0 ? Hex("#3f8cff") : Hex("#ffb52e");
                    vv.Box(new Vector3(0, 0.1f, 0), new Vector3(0.15f, 0.2f, 0.12f), shirt);
                    vv.Box(new Vector3(0, 0.29f, 0), new Vector3(0.17f, 0.17f, 0.17f), Hex("#ffd2a6"));
                    vv.Box(new Vector3(-0.04f, 0.31f, -0.087f), new Vector3(0.03f, 0.04f, 0.01f), Hex("#222222"));
                    vv.Box(new Vector3(0.04f, 0.31f, -0.087f), new Vector3(0.03f, 0.04f, 0.01f), Hex("#222222"));
                    vv.Box(new Vector3(0, 0.39f, 0), new Vector3(0.18f, 0.04f, 0.18f), i == 0 ? Hex("#6b3d1f") : Hex("#2b2b2b"));
                    var vg = MeshObj("Villager" + i, go.transform, vv.Build("villager"), lit, new Vector3(i == 0 ? -0.33f : 0.33f, 0.0f, -0.4f));
                    f.vill[i] = vg.transform;
                }
            }
            if (k != FK.Hut) vis.transform.localRotation = Quaternion.Euler(0, (x * 37 + z * 11) % 4 * 90f, 0);
            feat[x, z] = f;
            f.pop = 1f;
            return f;
        }

        void RemoveFeature(Feature f) { if (feat[f.x, f.z] == f) feat[f.x, f.z] = null; if (f.t) Destroy(f.t.gameObject); predDirty = true; }

        // ---------------------------------------------------------------- water and waves
        static readonly Vector2Int[] D4 = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        static string DirName(Vector2Int d) => d.x < 0 ? "E" : d.x > 0 ? "W" : d.y < 0 ? "N" : "S";

        /// The calm sea: cells below sea level connected to the edge.
        void Sea()
        {
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) sea[x, z] = false;
            var q = new Queue<Vector2Int>();
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++)
                if ((x == 0 || z == 0 || x == N - 1 || z == N - 1) && Top(x, z) < SEA) { sea[x, z] = true; q.Enqueue(new Vector2Int(x, z)); }
            while (q.Count > 0)
            {
                var c = q.Dequeue();
                foreach (var d in D4)
                {
                    int ax = c.x + d.x, az = c.y + d.y;
                    if (!In(ax, az) || sea[ax, az] || Top(ax, az) >= SEA) continue;
                    sea[ax, az] = true; q.Enqueue(new Vector2Int(ax, az));
                }
            }
        }

        public static float WaveHeight(int round) => 2.75f + 0.3f * (round - 1) + (round % 4 == 0 ? 0.35f : 0f);

        void PickWave()
        {
            int r = wave + 1;
            H = WaveHeight(r);
            if (r == 1 && huts.Count > 1)
            {
                // the first wave comes from the side of the low hut
                var h = huts[1]; int dx = h.x - C, dz = h.z - C;
                dir = Mathf.Abs(dx) >= Mathf.Abs(dz) ? new Vector2Int(dx > 0 ? -1 : 1, 0) : new Vector2Int(0, dz > 0 ? -1 : 1);
            }
            else dir = D4[rng.Next(4)];
            dir2 = r % 4 == 0 ? new Vector2Int(dir.y, dir.x) * (rng.Next(2) == 0 ? 1 : -1) : Vector2Int.zero;
            predDirty = true;
        }

        /// Where a wave of height h travelling along d reaches, and how high: a max-level flood where water loses
        /// a little height per cell going forward, more going sideways, a lot going back. extra = virtual blocks (bot).
        public void Surge(Vector2Int d, float h, float[,] w, int[,] extra, int[,] par)
        {
            var open = new List<Vector3Int>();
            int ex = d.x < 0 ? N - 1 : d.x > 0 ? 0 : -1, ez = d.y < 0 ? N - 1 : d.y > 0 ? 0 : -1;
            for (int i = 0; i < N; i++)
            {
                int x = ex >= 0 ? ex : i, z = ez >= 0 ? ez : i;
                float top = Top(x, z) + (extra != null ? extra[x, z] : 0);
                if (h > top && h > w[x, z]) { w[x, z] = h; if (par != null) par[x, z] = -1; open.Add(new Vector3Int(x, z, 0)); }
            }
            int guard = 0;
            while (open.Count > 0 && guard++ < 5000)
            {
                int bi = 0; for (int i = 1; i < open.Count; i++) if (w[open[i].x, open[i].y] > w[open[bi].x, open[bi].y]) bi = i;
                var c = open[bi]; open.RemoveAt(bi);
                float lv = w[c.x, c.y];
                foreach (var s in D4)
                {
                    int ax = c.x + s.x, az = c.y + s.y; if (!In(ax, az)) continue;
                    float step = s == d ? 0.08f : s == -d ? 1.0f : 0.5f;
                    float cand = lv - step;
                    float top = Top(ax, az) + (extra != null ? extra[ax, az] : 0);
                    if (cand > top && cand > w[ax, az] + 0.001f) { w[ax, az] = cand; if (par != null) par[ax, az] = c.x * 100 + c.y; open.Add(new Vector3Int(ax, az, 0)); }
                }
            }
        }

        public void Predict(float[,] w, int[,] extra, int[,] par)
        {
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) { w[x, z] = 0; if (par != null) par[x, z] = -1; }
            Surge(dir, H, w, extra, par);
            if (dir2 != Vector2Int.zero) Surge(dir2, H - 0.3f, w, extra, par);
        }

        public bool HutHit(Feature h, float[,] w, int[,] extra = null) => w[h.x, h.z] > Top(h.x, h.z) + (extra != null ? extra[h.x, h.z] : 0);
        public int HutsInDanger() { int n = 0; foreach (var h in huts) if (!h.lost && HutHit(h, pred)) n++; return n; }
        public int HutsAlive() { int n = 0; foreach (var h in huts) if (!h.lost) n++; return n; }

        // the water mesh: calm sea plus the surge as ONE continuous height field. Cell corners are shared by the cells around
        // them (height = the highest wet cell, pulled down toward lower dry ground beside it), each wet cell is 4x4 sub-quads
        // interpolated between its corners, skirts fall from the edge to lower dry ground, and the sea frame shares the island's
        // border vertices so calm sea, surge and frame join without seams.
        const int WS = 4;
        const float SeaY = SEA - 0.1f, NoArrival = -999f;
        static readonly float[] outerXs = { -96.5f, -66.5f, -46.5f, -32.5f, -22.5f, -16.5f, -12.5f, -10.5f, -9f, -8f, -7.25f };
        float[] coordsOuter, coordsIsland, gridH = new float[0];
        readonly float[,] cornH = new float[N + 1, N + 1], cornA = new float[N + 1, N + 1], cornS = new float[N + 1, N + 1];
        readonly float[,] wD = new float[N, N], waterLv = new float[N, N];
        readonly float[,] arrT = new float[N, N];
        readonly List<Vector3> wv = new List<Vector3>(), wn = new List<Vector3>(); readonly List<Color> wc = new List<Color>();
        readonly List<Vector2> wuv = new List<Vector2>(); readonly List<int> wt = new List<int>();

        float CellLevel(int x, int z) => Mathf.Max(sea[x, z] ? SEA : 0f, shown[x, z]);

        void BuildWaterMesh()
        {
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) { float l = CellLevel(x, z); waterLv[x, z] = l > Top(x, z) + 0.02f ? l : 0f; }
            BuildWater(waterMesh, waterLv, true, true, arrT);
        }

        static float[] WaterCoords(bool outer)
        {
            var l = new List<float>();
            if (outer) l.AddRange(outerXs);
            for (int i = 0; i <= N * WS; i++) l.Add(-6.5f + i / (float)WS);
            if (outer) for (int i = outerXs.Length - 1; i >= 0; i--) l.Add(-outerXs[i]);
            return l.ToArray();
        }

        static float Bil(float[,] c, float fx, float fz)
        {
            int a = Mathf.Min((int)fx, N - 1), b = Mathf.Min((int)fz, N - 1); float u = fx - a, w = fz - b;
            return Mathf.Lerp(Mathf.Lerp(c[a, b], c[a + 1, b], u), Mathf.Lerp(c[a, b + 1], c[a + 1, b + 1], u), w);
        }

        bool WetAt(int x, int z, bool outer) => In(x, z) ? wD[x, z] > -50f : outer;

        // foam band along dry land that rises out of the water (distance to the nearest such cell, 0.3 wide)
        float EdgeFoam(float fx, float fz, float h)
        {
            int ix = Mathf.Min((int)fx, N - 1), iz = Mathf.Min((int)fz, N - 1); float f = 0;
            for (int x = ix - 1; x <= ix + 1; x++)
            for (int z = iz - 1; z <= iz + 1; z++)
            {
                if (!In(x, z) || wD[x, z] > -50f || Top(x, z) < h + 0.08f) continue;
                float dx = Mathf.Max(0, Mathf.Max(x - fx, fx - (x + 1))), dz = Mathf.Max(0, Mathf.Max(z - fz, fz - (z + 1)));
                f = Mathf.Max(f, 1 - Mathf.Sqrt(dx * dx + dz * dz) / 0.3f);
            }
            return f;
        }

        void BuildWater(Mesh m, float[,] lv, bool outer, bool foamEdges, float[,] arr = null)
        {
            // display height of each wet cell (a little under its level, like the calm sea at SEA - 0.1); dry = -100
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) wD[x, z] = lv[x, z] > 0 ? lv[x, z] - 0.1f : -100f;
            for (int a = 0; a <= N; a++)
            for (int b = 0; b <= N; b++)
            {
                float h = -100f, wtop = 0f, ar = NoArrival; bool shore = false;
                for (int q = 0; q < 4; q++)
                {
                    int cx = a - 1 + (q & 1), cz = b - 1 + (q >> 1);
                    if (!In(cx, cz)) { if (outer) h = Mathf.Max(h, SeaY); continue; }
                    if (wD[cx, cz] > -50f) { h = Mathf.Max(h, wD[cx, cz]); wtop = Mathf.Max(wtop, Top(cx, cz)); if (arr != null) ar = Mathf.Max(ar, arr[cx, cz]); }
                    else shore = true;
                }
                // a dry cell lower than the water, beside a wet one: the surface slopes down to it instead of hanging over it
                for (int q = 0; q < 4; q++)
                {
                    int cx = a - 1 + (q & 1), cz = b - 1 + (q >> 1);
                    if (!In(cx, cz) || wD[cx, cz] > -50f) continue;
                    int q1 = q ^ 1, q2 = q ^ 2;
                    bool edgeWet = WetAt(a - 1 + (q1 & 1), b - 1 + (q1 >> 1), outer) || WetAt(a - 1 + (q2 & 1), b - 1 + (q2 >> 1), outer);
                    float t = Top(cx, cz);
                    if (edgeWet && t < h) h = Mathf.Min(h, Mathf.Max(t + 0.06f, wtop + 0.04f));
                }
                if (h < -50f) h = outer ? SeaY : 0f;
                cornH[a, b] = h; cornA[a, b] = ar; cornS[a, b] = shore ? 1f : 0.5f;
            }

            var co = outer ? (coordsOuter ??= WaterCoords(true)) : (coordsIsland ??= WaterCoords(false));
            int n = co.Length;
            if (gridH.Length < n * n) gridH = new float[n * n];
            wv.Clear(); wn.Clear(); wc.Clear(); wuv.Clear(); wt.Clear();
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float X = co[i], Z = co[j];
                float fx = Mathf.Clamp(X + 6.5f, 0, N), fz = Mathf.Clamp(Z + 6.5f, 0, N);
                float h = Bil(cornH, fx, fz), r, g = 0, ar = NoArrival;
                float ox = Mathf.Max(0, Mathf.Abs(X) - 6.5f), oz = Mathf.Max(0, Mathf.Abs(Z) - 6.5f);
                float dd = Mathf.Sqrt(ox * ox + oz * oz);
                if (dd > 0.001f)
                {
                    // the sea frame: surge water spilling off the island eases back down to the calm sea
                    float k = Mathf.Clamp01(dd / 5.5f); k = k * k * (3 - 2 * k);
                    h = Mathf.Lerp(h, SeaY, k);
                    r = Mathf.Clamp01(1 - dd / 6f) * 0.5f;
                    if (k < 1) ar = Bil(cornA, fx, fz);
                }
                else
                {
                    r = Bil(cornS, fx, fz);
                    ar = Bil(cornA, fx, fz);
                    if (foamEdges) g = EdgeFoam(fx, fz, h);
                }
                if (foamEdges) { float s = Mathf.Clamp01((h - SeaY - 0.04f) / 0.3f); g = Mathf.Max(g, 0.22f * s); }
                gridH[i * n + j] = h;
                wv.Add(new Vector3(X, h, Z)); wc.Add(new Color(r, Mathf.Clamp01(g), 0, 1)); wuv.Add(new Vector2(ar, 0));
            }
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                int i0 = Mathf.Max(i - 1, 0), i1 = Mathf.Min(i + 1, n - 1), j0 = Mathf.Max(j - 1, 0), j1 = Mathf.Min(j + 1, n - 1);
                float sx = (gridH[i1 * n + j] - gridH[i0 * n + j]) / (co[i1] - co[i0]);
                float sz = (gridH[i * n + j1] - gridH[i * n + j0]) / (co[j1] - co[j0]);
                wn.Add(new Vector3(-sx, 1, -sz).normalized);
            }
            for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < n - 1; j++)
            {
                float cx = (co[i] + co[i + 1]) * 0.5f, cz = (co[j] + co[j + 1]) * 0.5f;
                if (Mathf.Abs(cx) < 6.5f && Mathf.Abs(cz) < 6.5f)
                {
                    int x = Mathf.FloorToInt(cx + 6.5f), z = Mathf.FloorToInt(cz + 6.5f);
                    if (wD[x, z] < -50f) continue;
                }
                else if (!outer) continue;
                int q0 = i * n + j, q1 = q0 + 1, q2 = q0 + n, q3 = q2 + 1;
                wt.Add(q0); wt.Add(q1); wt.Add(q2); wt.Add(q2); wt.Add(q1); wt.Add(q3);
            }
            // skirts: where a wet cell meets lower dry ground, a foamy fall from the edge down to that ground
            if (foamEdges)
            {
                int o = outer ? outerXs.Length : 0;
                for (int x = 0; x < N; x++)
                for (int z = 0; z < N; z++)
                {
                    if (wD[x, z] < -50f) continue;
                    foreach (var d in D4)
                    {
                        int ax = x + d.x, az = z + d.y;
                        if (!In(ax, az) || wD[ax, az] > -50f) continue;
                        float bot = Top(ax, az) - 0.03f;
                        int b = wv.Count; bool any = false;
                        var nrm = new Vector3(d.x, 0, d.y);
                        for (int k = 0; k <= WS; k++)
                        {
                            int gi = d.x != 0 ? o + (d.x > 0 ? x + 1 : x) * WS : o + x * WS + k;
                            int gj = d.x != 0 ? o + z * WS + k : o + (d.y > 0 ? z + 1 : z) * WS;
                            int id = gi * n + gj; var p = wv[id];
                            if (p.y > bot + 0.02f) any = true;
                            wv.Add(p); wn.Add(nrm); wc.Add(new Color(0.8f, 0.7f, 0, 1)); wuv.Add(wuv[id]);
                            wv.Add(new Vector3(p.x, Mathf.Min(bot, p.y), p.z)); wn.Add(nrm); wc.Add(new Color(0.8f, 0.95f, 0, 0)); wuv.Add(wuv[id]);
                        }
                        if (!any) { wv.RemoveRange(b, wv.Count - b); wn.RemoveRange(b, wn.Count - b); wc.RemoveRange(b, wc.Count - b); wuv.RemoveRange(b, wuv.Count - b); continue; }
                        for (int k = 0; k < WS; k++)
                        {
                            int t0 = b + k * 2, b0 = t0 + 1, t1 = t0 + 2, b1 = t0 + 3;
                            if (wv[t0].y <= wv[b0].y + 0.01f && wv[t1].y <= wv[b1].y + 0.01f) continue;
                            // wind it to face the dry side
                            var e = wv[t1] - wv[t0]; e.y = 0;
                            bool flip = Vector3.Dot(Vector3.Cross(e, Vector3.down), nrm) < 0;
                            if (!flip) { wt.Add(t0); wt.Add(t1); wt.Add(b1); wt.Add(t0); wt.Add(b1); wt.Add(b0); }
                            else { wt.Add(t0); wt.Add(b1); wt.Add(t1); wt.Add(t0); wt.Add(b0); wt.Add(b1); }
                        }
                    }
                }
            }
            m.Clear(); m.SetVertices(wv); m.SetNormals(wn); m.SetColors(wc); m.SetUVs(0, wuv); m.SetTriangles(wt, 0);
            m.bounds = new Bounds(Vector3.zero, new Vector3(200, 20, 200));
        }

        // ---------------------------------------------------------------- huts
        Feature AddHut(int x, int z)
        {
            var f = AddFeature(x, z, FK.Hut);
            huts.Add(f);
            return f;
        }

        void NewHut()
        {
            if (HutsAlive() >= 4) return;
            var cells = new List<Vector2Int>();
            for (int x = 2; x < N - 2; x++) for (int z = 2; z < N - 2; z++)
            {
                if (feat[x, z] != null || sea[x, z] || Top(x, z) < 2 || Top(x, z) > 3) continue;
                if (cols[x, z][cols[x, z].Count - 1].type != BT.Grass) continue;
                bool near = false;
                foreach (var h in huts) if (!h.lost && Mathf.Max(Mathf.Abs(h.x - x), Mathf.Abs(h.z - z)) < 2) near = true;
                if (!near) cells.Add(new Vector2Int(x, z));
            }
            if (cells.Count == 0) return;
            var c = cells[rng.Next(cells.Count)];
            AddHut(c.x, c.y);
            Ring(CellPos(c.x, c.y, Top(c.x, c.y) + 0.05f), new Color(1, 1, 0.7f, 0.9f), 2f);
            Float(CellPos(c.x, c.y, Top(c.x, c.y) + 1.6f), "NEW HUT!", Hex("#fff36b"));
        }

        // ---------------------------------------------------------------- game flow
        public void StartGame()
        {
            ShowTitle(false); ShowOver(false);
            if (wave > 0 || state == GameState.Over || HutsAlive() < huts.Count) NewIsland(seed + 1);
            wood = 0; stone = 0; shownWood = shownStone = 0; tool = null; placedTotal = choppedTotal = 0;
            BeginDay();
            sfx.StartJingle(); sfx.Music(true);
            Hint("chop", "TAP TREES TO CHOP!");
        }

        void BeginDay()
        {
            state = GameState.Day;
            dayLen = wave == 0 ? 24f : Mathf.Max(13f, 19f - wave);
            dayT = dayLen; predDirty = true; lastTick = 99;
        }

        public void TideNow() { if (state == GameState.Day) dayT = Mathf.Min(dayT, 0.01f); }

        void StartWave()
        {
            state = GameState.Tide; waveT = 0; waveDone = false; impacted = false; lostThisWave = 0;
            Predict(surge, null, null);
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) { splashed[x, z] = false; arrT[x, z] = NoArrival; }
            sfx.Wave();
            ReleaseStroke();
            Hint("", "");
        }

        // progress of the crest along d for a cell: 0 at the entry edge, 1 at the far edge
        static float Along(Vector2Int d, int x, int z)
        {
            float p = d.x != 0 ? (d.x > 0 ? x : N - 1 - x) : (d.y > 0 ? z : N - 1 - z);
            return p / (N - 1);
        }

        const float WaveRun = 2.4f, WaveHold = 0.7f, WaveDrain = 1.3f;

        void UpdateWave(float dt)
        {
            waveT += dt;
            float s = Mathf.Clamp01(waveT / WaveRun) * 1.25f - 0.1f;
            bool changed = false;
            for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                float target = 0;
                if (surge[x, z] > 0)
                {
                    float a = Along(dir, x, z);
                    if (dir2 != Vector2Int.zero) a = Mathf.Min(a, Along(dir2, x, z));
                    if (s >= a) target = surge[x, z];
                }
                if (waveT > WaveRun + WaveHold) target = Mathf.Lerp(surge[x, z], 0, Mathf.Clamp01((waveT - WaveRun - WaveHold) / WaveDrain));
                if (waveT > WaveRun + WaveHold + WaveDrain) target = 0;
                if (Mathf.Abs(shown[x, z] - target) > 0.001f)
                {
                    bool arrive = shown[x, z] <= 0 && target > 0;
                    shown[x, z] = target; changed = true;
                    if (arrive) arrT[x, z] = waveT;
                    if (arrive && target > Top(x, z))
                    {
                        var fw = new Vector3(dir.x, 0, dir.y);
                        if (Random.value < 0.6f) for (int k = 0; k < 2; k++) Drop(CellPos(x, z, target - 0.1f) + Random.insideUnitSphere * 0.35f, fw * Random.Range(1f, 3f) + Vector3.up * Random.Range(2f, 4f) + Random.insideUnitSphere, Random.Range(0.08f, 0.18f), Random.Range(0.4f, 0.7f));
                        // water slams into the dry neighbours: spray
                        foreach (var d in D4)
                        {
                            int ax = x + d.x, az = z + d.y;
                            if (!In(ax, az) || splashed[ax, az] || surge[ax, az] > Top(ax, az)) continue;
                            if (Top(ax, az) > Top(x, z) && Top(ax, az) + 0.3f > SEA)
                            {
                                splashed[ax, az] = true;
                                var p = CellPos(ax, az, Mathf.Min(target, Top(ax, az)) + 0.3f) - new Vector3(d.x, 0, d.y) * 0.5f;
                                Splash(p, -new Vector3(d.x, 0, d.y), Mathf.Clamp(0.7f + (target - Top(x, z)) * 0.3f, 0.7f, 1.6f));
                                sfx.Splash();
                            }
                        }
                        var f = feat[x, z];
                        if (f != null && f.kind == FK.Hut && !f.lost) HutLost(f);
                    }
                }
            }
            if (changed) BuildWaterMesh();
            // crest object
            UpdateCrest(true, s);
            if (!impacted && s > 0.35f) { impacted = true; shake = 0.6f; }
            if (!waveDone && waveT > WaveRun + 0.2f) AfterImpact();
            if (waveT > WaveRun + WaveHold + WaveDrain + 1.0f) EndWave();
        }

        void HutLost(Feature h)
        {
            h.lost = true; lostThisWave++;
            if (feat[h.x, h.z] == h) feat[h.x, h.z] = null;
            var d = new Doomed { t = h.t, mode = 2, start = h.t.position };
            var away = new Vector3(dir.x, 0, dir.y); d.drift = away;
            var col = h.t.GetComponent<Collider>(); if (col) Destroy(col);
            doomed.Add(d);
            Float(h.t.position + Vector3.up * 1.6f, "HUT LOST!", Hex("#ff8a7a"));
            sfx.Fell();
            predDirty = true;
        }

        void AfterImpact()
        {
            waveDone = true;
            // damage: wood at the waterline on the side the water came from; overtopped wood tops wash away
            for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                var col = cols[x, z]; if (col.Count == 0) continue;
                if (surge[x, z] > Top(x, z))
                {
                    var top = col[col.Count - 1];
                    if (top.type == BT.Wood && col.Count > 1 && feat[x, z] == null) { top.hp--; if (top.hp <= 0) RemoveBlock(x, z, col.Count - 1, true); else Crack(top); }
                    continue;
                }
                float imp = 0;
                foreach (var d in D4) { int ax = x + d.x, az = z + d.y; if (In(ax, az)) imp = Mathf.Max(imp, surge[ax, az]); }
                if (imp <= SEA + 0.6f) continue;
                int y = Mathf.Min(Mathf.FloorToInt(imp), col.Count - 1);
                for (; y >= 0; y--) if (col[y].type == BT.Wood) break;
                if (y < 0 || y < imp - 2) continue;
                var b = col[y]; b.hp--;
                if (b.hp <= 0) RemoveBlock(x, z, y, true); else Crack(b);
            }
            // trees, logs and saplings under the surge are lost
            for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                var f = feat[x, z];
                if (f == null || f.kind == FK.Hut || surge[x, z] <= Top(x, z)) continue;
                Doom(f.t, f.kind == FK.Tree || f.kind == FK.Palm ? 0 : 1);
                feat[x, z] = null;
                if (f.kind == FK.Tree || f.kind == FK.Palm) sfx.Fell();
            }
        }

        void Crack(Block b) { b.t.GetComponent<MeshFilter>().sharedMesh = Cracked(); Bits(b.t.position, cWood, 4, 2f); }

        void EndWave()
        {
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) { shown[x, z] = 0; surge[x, z] = 0; arrT[x, z] = NoArrival; }
            Sea(); BuildWaterMesh();
            wave++;
            int alive = HutsAlive();
            if (alive == 0) { GameOver(); return; }
            saved += alive * 2;
            bannerLbl.text = lostThisWave == 0 ? "ALL " + alive + " HUTS SAFE!" : alive + " HUT" + (alive > 1 ? "S" : "") + " SAFE";
            bannerLbl.color = lostThisWave == 0 ? Hex("#fff36b") : Hex("#ffd0a0");
            bannerT = 0;
            if (lostThisWave == 0) { sfx.Held(); foreach (var h in huts) if (!h.lost) Confetti(h.t.position + Vector3.up * 1.2f); }
            Float(CellPos(C, C, 5.5f), "+" + alive * 2 + " SAVED", Hex("#9dff8a"));
            Washups();
            NewHut();
            PickWave();
            BeginDay();
        }

        void Washups()
        {
            var shoreCells = new List<Vector2Int>(); var dry = new List<Vector2Int>();
            for (int x = 1; x < N - 1; x++)
            for (int z = 1; z < N - 1; z++)
            {
                if (sea[x, z] || feat[x, z] != null) continue;
                bool sh = false; foreach (var d in D4) if (sea[x + d.x, z + d.y]) sh = true;
                if (sh && Top(x, z) <= 3) shoreCells.Add(new Vector2Int(x, z));
                else if (Top(x, z) <= 4 && cols[x, z].Count > 0 && cols[x, z][cols[x, z].Count - 1].type == BT.Grass) dry.Add(new Vector2Int(x, z));
            }
            Shuffle(shoreCells); Shuffle(dry);
            int logs = 3 + rng.Next(2), pebs = 1 + rng.Next(2), k = 0;
            if (k < shoreCells.Count) { AddFeature(shoreCells[k].x, shoreCells[k].y, FK.Chest); k++; }
            for (int i = 0; i < logs && k < shoreCells.Count; i++, k++) AddFeature(shoreCells[k].x, shoreCells[k].y, FK.Log);
            for (int i = 0; i < pebs && k < shoreCells.Count; i++, k++) AddFeature(shoreCells[k].x, shoreCells[k].y, FK.Pebble);
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++)
            {
                var f = feat[x, z];
                if (f != null && f.kind == FK.Sapling) { RemoveFeature(f); AddFeature(x, z, FK.Tree); }
            }
            for (int i = 0; i < 2 && i < dry.Count; i++) AddFeature(dry[i].x, dry[i].y, FK.Sapling);
        }

        Mesh Cracked()
        {
            if (crackedMesh) return crackedMesh;
            crackedMesh = ColorCube(Tint(cCrack, 0.08f), cCrack, false, true);
            return crackedMesh;
        }

        void GameOver()
        {
            state = GameState.Over; overT = 0;
            int survived = wave - 1;
            if (survived > best) { best = survived; PlayerPrefs.SetInt("cove_best", best); }
            sfx.Fail(); sfx.Music(false);
            overTitle.text = "VILLAGE LOST!";
            overBody.text = "WAVES SURVIVED: " + survived + "\nVILLAGERS SAVED: " + saved + "\nBEST: " + best;
            ReleaseStroke();
        }

        void Doom(Transform t, int mode)
        {
            var d = new Doomed { t = t, mode = mode, start = t.position };
            var away = t.position; away.y = 0; if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            d.axis = Vector3.Cross(Vector3.up, away.normalized);
            d.drift = away.normalized;
            var col = t.GetComponent<Collider>(); if (col) Destroy(col);
            doomed.Add(d);
        }

        // ---------------------------------------------------------------- the wave
        // A stylised breaking wave: a profile (back slope, curling lip, hollow face) swept along a 24-unit row of slices,
        // rebuilt every frame. Each slice rides the flood under it: it rises toward the level the surge reaches there and
        // collapses onto walls that hold. It waits on the horizon during the day (growing and curling as time runs out), then
        // rolls in, crashes over the island and leaves white water behind.
        class CrestFx
        {
            public Transform root; public Mesh mesh; public Vector3[] v; public Color[] c; public Vector2[] uv;
            public float[] T, B, tmpT; public bool[] blocked, burst; public float foot, sprayAcc, mistAcc; public bool crashed, init;
        }
        const int CW = 49, CKb = 7, CK1 = 9, CK2 = 5, CK3 = 7, CK = CKb + CK1 + CK2 + CK3, CTip = CKb + CK1 - 1;
        const float CHalf = 12f;
        CrestFx cA, cB;
        ParticleSystem drops, mist;
        Material waveMat;
        float waterFlow;

        static float Sm(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        void UpdateCrest(bool running, float s)
        {
            if (cA == null) BuildCrest();
            bool show = state == GameState.Day || (state == GameState.Tide && waveT < WaveRun + 0.6f);
            crest.gameObject.SetActive(show);
            crest2.gameObject.SetActive(show && dir2 != Vector2Int.zero);
            crestLbl.gameObject.SetActive(state == GameState.Day);
            float dt = Mathf.Min(Time.deltaTime, 0.05f) * simSpeed;
            var main = drops.main; main.simulationSpeed = simSpeed; var mm = mist.main; mm.simulationSpeed = simSpeed;
            if (!show) { cA.init = cB.init = false; SetWaveShade(false); return; }
            PlaceCrest(cA, dir, H, running, s, dt);
            if (dir2 != Vector2Int.zero) PlaceCrest(cB, dir2, H - 0.3f, running, s, dt); else cB.init = false;
            SetWaveShade(running);
            var fwd = new Vector3(dir.x, 0, dir.y);
            crestLbl.transform.position = -fwd * 5.6f + Vector3.up * (H * 0.5f + 2.6f + Mathf.Sin(clock * 3f) * 0.15f);
            crestLbl.transform.rotation = cam.transform.rotation;
            crestLbl.text = (dir2 != Vector2Int.zero ? "BIG WAVE\n" : "WAVE ") + H.ToString("0.0") + "m";
        }

        void OnDestroy() { Shader.SetGlobalVector("_CoveWaveA", Vector4.zero); Shader.SetGlobalVector("_CoveWaveB", Vector4.zero); }

        // the shade a rolling wave throws ahead of itself, read by the lit and water shaders
        void SetWaveShade(bool running)
        {
            float k = running ? 0.42f * Sm(waveT / 0.4f) * (1f - Mathf.Clamp01((waveT - WaveRun) / 0.6f)) : 0f;
            Shader.SetGlobalVector("_CoveWaveA", k > 0 ? new Vector4(dir.x, dir.y, cA.foot + 0.3f, k) : Vector4.zero);
            Shader.SetGlobalVector("_CoveWaveB", k > 0 && dir2 != Vector2Int.zero ? new Vector4(dir2.x, dir2.y, cB.foot + 0.3f, k) : Vector4.zero);
        }

        // water level a slice of the wave is heading into; blocked = a wall or high ground holds it there
        float LevelAhead(Vector3 p, Vector3 fwd, Vector3 right, float h, out bool blocked)
        {
            blocked = false;
            float along = Vector3.Dot(p, fwd), side = Vector3.Dot(p, right);
            if (Mathf.Abs(side) > 6.5f) return along < 6.5f ? h : SEA;
            if (along > 6.5f) return SEA;
            int x = Mathf.Clamp(Mathf.RoundToInt(p.x + C), 0, N - 1), z = Mathf.Clamp(Mathf.RoundToInt(p.z + C), 0, N - 1);
            if (surge[x, z] > Top(x, z)) return surge[x, z];
            blocked = true; return Top(x, z);
        }

        float LevelBehind(Vector3 p)
        {
            int x = Mathf.RoundToInt(p.x + C), z = Mathf.RoundToInt(p.z + C);
            if (!In(x, z)) return SeaY;
            float l = CellLevel(x, z);
            return l > Top(x, z) ? l - 0.1f : Mathf.Max(SeaY, Top(x, z) - 0.3f);
        }

        void PlaceCrest(CrestFx cf, Vector2Int d, float h, bool running, float s, float dt)
        {
            var fwd = new Vector3(d.x, 0, d.y); var right = new Vector3(fwd.z, 0, -fwd.x);
            float grow = running ? 1f : Mathf.Lerp(0.35f, 1f, 1f - Mathf.Clamp01(dayT / Mathf.Max(1f, dayLen)));
            float su = waveT / WaveRun * 1.25f - 0.1f;
            // the foot follows the flood front (cells fill when the crest reaches them), easing out of its waiting spot
            float foot = running ? -6f + 12f * su + Mathf.Lerp(-1.4f, 0.55f, Sm(waveT / 0.5f)) : -8.6f + Mathf.Sin(clock * 1.6f) * 0.15f;
            float fade = running ? 1f - Mathf.Clamp01((waveT - WaveRun) / 0.6f) : 1f;
            cf.root.SetPositionAndRotation(fwd * foot, Quaternion.LookRotation(fwd));
            cf.foot = foot;
            float follow = cf.init ? 1f - Mathf.Exp(-dt * 12f) : 1f;
            float rise = 0, crash = 0, bore = 0;
            for (int i = 0; i < CW; i++)
            {
                float x = -CHalf + i * (2f * CHalf / (CW - 1));
                float taper = Sm((CHalf - Mathf.Abs(x)) / 3.2f);
                float T, B; bool blk = false;
                if (!running)
                {
                    T = SeaY + (h + 0.8f - SeaY) * grow * (1f + 0.06f * Mathf.Sin(x * 0.7f + clock * 1.3f));
                    B = SeaY;
                }
                else
                {
                    float si = s + 0.045f * Mathf.Sin(x * 0.55f + d.x * 1.3f + d.y * 2.1f);
                    rise = Sm((si + 0.1f) / 0.34f); crash = Sm((si - 0.24f) / 0.18f);
                    float bump = Mathf.Lerp(Mathf.Lerp(1.0f, 1.0f + 0.4f * h, rise), 0.7f, crash);
                    float lvA = LevelAhead(fwd * (foot + 0.5f) + right * x, fwd, right, h, out blk);
                    T = blk ? lvA + 0.2f : lvA - 0.1f + bump;
                    B = LevelBehind(fwd * (foot - 0.7f) + right * x);
                    T = Mathf.Max(T, B + 0.25f);
                    T = Mathf.Lerp(B - 0.4f, T, fade);
                }
                T = Mathf.Lerp(B - 0.3f, T, taper);
                if (!cf.init) { cf.T[i] = T; cf.B[i] = B; }
                cf.T[i] = Mathf.Lerp(cf.T[i], T, follow); cf.B[i] = Mathf.Lerp(cf.B[i], B, follow);
                cf.blocked[i] = running && blk && taper > 0.5f && fade > 0.5f && (i & 1) == 0;
            }
            for (int i = 0; i < CW; i++) cf.tmpT[i] = (cf.T[Mathf.Max(i - 1, 0)] + 2f * cf.T[i] + cf.T[Mathf.Min(i + 1, CW - 1)]) * 0.25f;
            for (int i = 0; i < CW; i++)
            {
                float x = -CHalf + i * (2f * CHalf / (CW - 1));
                float taper = Sm((CHalf - Mathf.Abs(x)) / 3.2f);
                float c, foam;
                if (!running)
                {
                    c = Mathf.Lerp(0.1f, 0.62f, grow) + 0.06f * Mathf.Sin(clock * 2.1f + x * 0.4f);
                    foam = 0.3f + 0.16f * grow; crash = 0;
                }
                else
                {
                    float si = s + 0.045f * Mathf.Sin(x * 0.55f + d.x * 1.3f + d.y * 2.1f);
                    rise = Sm((si + 0.1f) / 0.34f); crash = Sm((si - 0.24f) / 0.18f); bore = Sm((si - 0.4f) / 0.22f);
                    c = Mathf.Lerp(Mathf.Lerp(0.6f, 1f, rise), 0.3f, bore);
                    foam = Mathf.Lerp(0.45f, 0.62f, rise) + 0.3f * crash;
                }
                float Ti = cf.tmpT[i], Bi = cf.B[i];
                float R0 = Mathf.Clamp((Ti - SeaY) * 0.33f, 0.25f, 1.8f) * (1f - 0.3f * crash) * Mathf.Lerp(0.3f, 1f, taper);
                Profile(cf, i, x, Ti, Bi, c * taper, R0, foam, crash);
            }
            cf.mesh.vertices = cf.v; cf.mesh.colors = cf.c; cf.mesh.uv = cf.uv;
            cf.mesh.RecalculateNormals();
            cf.init = true;
            CrestSpray(cf, fwd, running, s, grow, fade, dt);
        }

        // one slice of the profile: back slope, outer lip spiral, inner lip, face down to the foot (local z forward, y world height)
        void Profile(CrestFx cf, int i, float x, float T, float B, float c, float R0, float foam, float crash)
        {
            int o = i * CK;
            float Bb = B - 0.35f, Lb = Mathf.Clamp(1.5f + 1.7f * (T - B), 2f, 7f);
            float cc = Mathf.Clamp01(c);
            float thm = Mathf.PI * (0.25f + 0.7f * cc), thr = Mathf.Min(thm, Mathf.PI * 0.5f);
            float cy = T - R0, span = Mathf.Max(T - SeaY, 0.3f);
            pCf = cf; pIdx = o; pX = x; pBase = Mathf.Min(B, SeaY + 0.6f) - 0.5f; pSpan = Mathf.Max(T - pBase, 0.3f); pArc = 0; pPrev = new Vector2(-Lb, Bb);
            for (int j = 0; j < CKb; j++)
            {
                float t = j / (float)CKb, e = t * t * (3 - 2 * t);
                PPut(new Vector2(-Lb * (1 - t), Bb + (T - Bb) * e), foam * Sm((e - 0.88f) / 0.12f) * 0.55f + crash * 0.3f * e * e, 0.65f * Sm((e - 0.45f) / 0.55f));
            }
            for (int j = 0; j < CK1; j++)
            {
                float u = j / (CK1 - 1f), th = thm * u, R = R0 * (1 - 0.3f * th / Mathf.PI);
                // when it crashes the lip droops toward the water ahead
                float droop = crash * R0 * 0.7f * u * u;
                PPut(new Vector2(R * Mathf.Sin(th), cy + R * Mathf.Cos(th) - droop), Mathf.Lerp(foam * 0.45f, foam * 1.5f + 0.15f, u * u), 1f);
            }
            Vector2 pr = Vector2.zero;
            for (int j = 0; j < CK2; j++)
            {
                float u = j / (CK2 - 1f), th = Mathf.Lerp(thm, thr, u);
                float R = R0 * (1 - 0.3f * th / Mathf.PI) - R0 * (0.1f + 0.45f * cc * u * u * (3 - 2 * u));
                float droop = crash * R0 * 0.7f * (1 - u) * (1 - u);
                pr = new Vector2(R * Mathf.Sin(th), cy + R * Mathf.Cos(th) - droop);
                PPut(pr, foam * (1.4f - 0.9f * u), 0.85f);
            }
            var pf = new Vector2(Mathf.Lerp(R0 * 0.9f + 0.45f * span, -0.45f * R0, cc), -1.2f);
            var cvx = new Vector2(pr.x + (pf.x - pr.x) * 0.8f, pr.y - (pr.y - pf.y) * 0.15f);
            var ccv = new Vector2(pf.x, pr.y - (pr.y - pf.y) * 0.35f);
            var q = Vector2.Lerp(cvx, ccv, cc);
            for (int j = 1; j <= CK3; j++)
            {
                float t = j / (float)CK3;
                var p = (1 - t) * (1 - t) * pr + 2 * (1 - t) * t * q + t * t * pf;
                PPut(p, foam * 0.18f * (1 - t) + crash * 0.4f * (1 - t) * (1 - t), 0.7f * (1 - t));
            }
        }

        CrestFx pCf; int pIdx; float pX, pSpan, pBase, pArc; Vector2 pPrev;
        void PPut(Vector2 p, float g, float b)
        {
            pArc += (p - pPrev).magnitude; pPrev = p;
            float hf = Mathf.Clamp01((p.y - pBase) / pSpan);
            pCf.v[pIdx] = new Vector3(pX, p.y, p.x); pCf.c[pIdx] = new Color(hf, Mathf.Clamp01(g), b, 1); pCf.uv[pIdx] = new Vector2(pArc, pX);
            pIdx++;
        }

        Vector3 CrestPoint(CrestFx cf, int i, int k) => cf.root.TransformPoint(cf.v[i * CK + k]);

        void CrestSpray(CrestFx cf, Vector3 fwd, bool running, float s, float grow, float fade, float dt)
        {
            float rate = running ? (s < 0.3f ? 70f : 40f) * fade : 7f * grow, mrate = running ? 10f * fade : 1.6f * grow;
            cf.sprayAcc += rate * dt; cf.mistAcc += mrate * dt;
            while (cf.sprayAcc >= 1f)
            {
                cf.sprayAcc -= 1f;
                int i = Random.Range(6, CW - 6);
                var p = CrestPoint(cf, i, running && s > 0.35f ? CK - CK3 + 1 : CTip);
                var v = fwd * Random.Range(1.5f, running ? 4.5f : 2f) + Vector3.up * Random.Range(1.5f, running ? 4.5f : 2.5f) + Random.insideUnitSphere * 1.2f;
                Drop(p, v, Random.Range(0.12f, 0.28f), Random.Range(0.5f, 0.9f));
            }
            while (cf.mistAcc >= 1f)
            {
                cf.mistAcc -= 1f;
                int i = Random.Range(6, CW - 6);
                var p = CrestPoint(cf, i, CTip - 2);
                Mist(p, fwd * Random.Range(0.5f, 2f) + Vector3.up * Random.Range(0.3f, 1.2f), Random.Range(1.1f, 2f), Random.Range(0.7f, 1.1f), 0.7f);
            }
            if (!running) { cf.crashed = false; for (int i = 0; i < CW; i++) cf.burst[i] = false; return; }
            // the crash: a burst of spray along the whole lip
            if (!cf.crashed && s > 0.3f)
            {
                cf.crashed = true;
                for (int i = 4; i < CW - 4; i += 2)
                {
                    var p = CrestPoint(cf, i, CTip);
                    for (int j = 0; j < 5; j++)
                        Drop(p + Random.insideUnitSphere * 0.5f, fwd * Random.Range(2f, 6f) + Vector3.up * Random.Range(3.5f, 8f) + Random.insideUnitSphere * 2f, Random.Range(0.16f, 0.4f), Random.Range(0.7f, 1.2f));
                    Mist(p + fwd * 0.6f, fwd * Random.Range(1f, 2.5f) + Vector3.up * Random.Range(1.5f, 3f), Random.Range(2.2f, 3.4f), Random.Range(0.9f, 1.3f), 0.9f);
                }
            }
            // slices running into a wall that holds: they burst upward against it
            for (int i = 0; i < CW; i++)
            {
                if (!cf.blocked[i] || cf.burst[i]) continue;
                cf.burst[i] = true;
                var p = CrestPoint(cf, i, CTip);
                for (int j = 0; j < 6; j++) Drop(p, Vector3.up * Random.Range(3f, 6.5f) - fwd * Random.Range(0f, 1.5f) + Random.insideUnitSphere * 1.5f, Random.Range(0.14f, 0.3f), Random.Range(0.6f, 1f));
                Mist(p, Vector3.up * 1.5f, Random.Range(1.2f, 2f), 0.9f, 0.7f);
            }
        }

        void BuildCrest()
        {
            cA = MakeCrest("Crest"); cB = MakeCrest("Crest2"); crest = cA.root; crest2 = cB.root;
            var go = new GameObject("CrestLabel"); go.transform.SetParent(world, false);
            crestLbl = go.AddComponent<TextMeshPro>();
            crestLbl.font = font; if (fontOutline) crestLbl.fontSharedMaterial = fontOutline;
            crestLbl.fontSize = 7; crestLbl.color = Hex("#ffffff"); crestLbl.alignment = TextAlignmentOptions.Center;
            crestLbl.textWrappingMode = TextWrappingModes.NoWrap;
        }

        CrestFx MakeCrest(string name)
        {
            var cf = new CrestFx
            {
                v = new Vector3[CW * CK], c = new Color[CW * CK], uv = new Vector2[CW * CK],
                T = new float[CW], B = new float[CW], tmpT = new float[CW], blocked = new bool[CW], burst = new bool[CW]
            };
            var tri = new int[(CW - 1) * (CK - 1) * 6]; int t = 0;
            for (int i = 0; i < CW - 1; i++)
            for (int k = 0; k < CK - 1; k++)
            {
                int a = i * CK + k, b = a + 1, c2 = a + CK, d = c2 + 1;
                tri[t++] = a; tri[t++] = b; tri[t++] = c2; tri[t++] = c2; tri[t++] = b; tri[t++] = d;
            }
            cf.mesh = new Mesh { name = name }; cf.mesh.MarkDynamic();
            cf.mesh.vertices = cf.v; cf.mesh.colors = cf.c; cf.mesh.uv = cf.uv; cf.mesh.triangles = tri;
            cf.mesh.bounds = new Bounds(Vector3.zero, new Vector3(30, 20, 30));
            var go = MeshObj(name, world, cf.mesh, waveMat, Vector3.zero, true);
            cf.root = go.transform;
            return cf;
        }

        // ---------------------------------------------------------------- spray particles
        void BuildSpray()
        {
            var dropMat = new Material(fxShader); dropMat.SetFloat("_Soft", 0); dropMat.SetFloat("_UseVC", 1); dropMat.SetColor("_Color", Color.white);
            dropMat.SetFloat("_Src", (float)BlendMode.SrcAlpha); dropMat.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); dropMat.renderQueue = 3015;
            drops = MakePS("Drops", dropMat, null, 700, 1.5f);
            var sol = drops.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.7f, 0.9f), new Keyframe(1, 0)));
            var mistMat = new Material(fxShader); mistMat.SetFloat("_Soft", 3); mistMat.SetFloat("_UseVC", 1); mistMat.SetColor("_Color", Color.white);
            mistMat.SetFloat("_Src", (float)BlendMode.SrcAlpha); mistMat.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); mistMat.renderQueue = 3020;
            mist = MakePS("Mist", mistMat, null, 160, -0.06f);
            var ms = mist.sizeOverLifetime; ms.enabled = true;
            ms.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.45f, 1, 1.3f));
            var mc = mist.colorOverLifetime; mc.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                       new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0, 1) });
            mc.color = gr;
            var lv = mist.limitVelocityOverLifetime; lv.enabled = true; lv.drag = 1.6f;
        }

        ParticleSystem MakePS(string name, Material mat, Mesh mesh, int max, float gravity)
        {
            var go = new GameObject(name); go.transform.SetParent(fxRoot, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max; main.startSpeed = 0; main.gravityModifier = gravity; main.startRotation3D = false;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enableGPUInstancing = false;
            if (mesh != null) { r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = mesh; }
            else { r.renderMode = ParticleSystemRenderMode.Billboard; r.sortMode = ParticleSystemSortMode.None; }
            ps.Play();
            return ps;
        }

        static readonly Color dropA = new Color(1f, 1f, 1f), dropB = new Color(0.72f, 0.94f, 1f);

        void Drop(Vector3 p, Vector3 v, float size, float life)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = p, velocity = v, startSize = size, startLifetime = life,
                startColor = Color.Lerp(dropA, dropB, Random.value * Random.value),
                rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-400f, 400f)
            };
            drops.Emit(e, 1);
        }

        void Mist(Vector3 p, Vector3 v, float size, float life, float alpha)
        {
            var e = new ParticleSystem.EmitParams
            {
                position = p, velocity = v, startSize = size, startLifetime = life,
                startColor = new Color(1f, 1f, 1f, alpha), rotation = Random.Range(0f, 360f)
            };
            mist.Emit(e, 1);
        }

        // water slamming into a wall: a fan of droplets thrown up and back, a puff of mist and a ring
        void Splash(Vector3 p, Vector3 back, float power)
        {
            int n = Mathf.RoundToInt(12 * power);
            for (int i = 0; i < n; i++)
                Drop(p + Random.insideUnitSphere * 0.3f, back * Random.Range(0.5f, 2.5f) + Vector3.up * Random.Range(4f, 8f) * Mathf.Sqrt(power) + Random.insideUnitSphere * 1.5f,
                     Random.Range(0.14f, 0.34f), Random.Range(0.6f, 1.0f));
            for (int i = 0; i < 3; i++) Mist(p + Vector3.up * 0.4f, Vector3.up * Random.Range(1.2f, 2.8f) + back * 0.6f + Random.insideUnitSphere * 0.5f, Random.Range(1.1f, 1.9f), Random.Range(0.7f, 1f), 0.8f);
            Ring(p - Vector3.up * 0.25f, new Color(1f, 1f, 1f, 0.85f), 1.8f);
        }

        // ---------------------------------------------------------------- actions
        public void Chop(Feature f)
        {
            if (f == null || f.t == null || f.kind == FK.Hut || state != GameState.Day) return;
            f.hp--; f.shake = 1f;
            bool st = f.kind == FK.Rock || f.kind == FK.Pebble;
            bool tree = f.kind == FK.Tree || f.kind == FK.Palm;
            var p = f.t.position + Vector3.up * (tree ? 0.9f : 0.3f);
            sfx.Chop(st);
            Bits(p, st ? cStone : (tree ? cLeaf : cWood), 6, 3.5f);
            if (tree) Bits(p, cTrunk, 3, 3f);
            shake = Mathf.Max(shake, 0.12f);
            if (f.hp > 0) return;
            int nw = 0, ns = 0;
            switch (f.kind) { case FK.Tree: nw = 4; break; case FK.Palm: nw = 3; break; case FK.Rock: ns = 3; break; case FK.Log: nw = 2; break; case FK.Pebble: ns = 1; break; case FK.Sapling: nw = 1; break; case FK.Chest: nw = 3; ns = 3; break; }
            wood += nw; stone += ns;
            choppedTotal++;
            for (int i = 0; i < nw; i++) Fly(p + Random.insideUnitSphere * 0.3f, 0, i * 0.07f);
            for (int i = 0; i < ns; i++) Fly(p + Random.insideUnitSphere * 0.3f, 1, (nw + i) * 0.07f);
            Float(p + Vector3.up * 0.6f, nw > 0 && ns > 0 ? "+" + nw + " +" + ns : "+" + (nw + ns), f.kind == FK.Chest ? Hex("#ffd23f") : ns > 0 ? cStoneT : Hex("#ffd27a"));
            if (f.kind == FK.Chest) Confetti(p);
            Bits(p, st ? cStone : cWood, 10, 5f);
            Ring(f.t.position + Vector3.up * 0.05f, new Color(1, 1, 1, 0.8f), 1.6f);
            RemoveFeature(f);
            if (!everChopped) { everChopped = true; Hint("select", "NOW TAP WOOD, THEN DRAG TO BUILD"); }
        }

        public void SelectTool(BT t)
        {
            tool = tool == t ? (BT?)null : t;
            if (t == BT.Wood) woodPunch = 0.8f; else stonePunch = 0.8f;
            sfx.Pop(4);
            if (tool != null && !everSelected) { everSelected = true; if (hintKey == "select" || hintKey == "chop") Hint("build", "DRAG ON THE ISLAND TO BUILD A WALL"); }
        }

        public bool TryPlace(int x, int z)
        {
            if (!In(x, z) || tool == null) return false;
            int key = x * 100 + z;
            if (stroke.Contains(key)) return false;
            stroke.Add(key);
            if (feat[x, z] != null || Top(x, z) >= MaxH) return false;
            var t = tool.Value;
            if ((t == BT.Wood ? wood : stone) <= 0)
            {
                if (!deniedThisStroke) { sfx.Denied(); if (t == BT.Wood) woodPunch = 1f; else stonePunch = 1f; Hint("need", "OUT OF " + (t == BT.Wood ? "WOOD" : "STONE") + "! CHOP MORE"); deniedThisStroke = true; }
                return false;
            }
            if (t == BT.Wood) { wood--; shownWood--; } else { stone--; shownStone--; }
            AddBlock(x, z, t, true);
            combo++; placedTotal++;
            sfx.Place(combo);
            predDirty = true;
            if (!everBuilt) { everBuilt = true; Hint("dry", "BLOCK THE WAVE! KEEP THE HUTS DRY"); }
            return true;
        }

        void Fly(Vector3 from, int kind, float delay)
        {
            var go = MeshObj("fly", fxRoot, BitMesh(kind == 1 ? cStone : cWood), lit, from, false);
            go.transform.localScale = Vector3.one * 0.28f;
            var f = new Flyer { t = go.transform, from = from, kind = kind, life = -delay, dur = 0.55f };
            f.ctrl = from + Vector3.up * 2.2f + Random.insideUnitSphere;
            flyers.Add(f);
        }

        // ---------------------------------------------------------------- fx
        void Bits(Vector3 p, Color c, int n, float speed)
        {
            for (int i = 0; i < n; i++)
            {
                var go = MeshObj("bit", fxRoot, BitMesh(Tint(c, Random.Range(-0.06f, 0.06f))), lit, p + Random.insideUnitSphere * 0.2f, false);
                float s = Random.Range(0.08f, 0.2f);
                go.transform.localScale = Vector3.one * s;
                var v = Random.insideUnitSphere * speed; v.y = Mathf.Abs(v.y) + speed * 0.6f;
                bits.Add(new Bit { t = go.transform, v = v, w = Random.insideUnitSphere * 720f, life = 0, max = Random.Range(0.6f, 1.1f), s = s, floor = -5f });
            }
        }

        void Confetti(Vector3 p)
        {
            Color[] cs = { Hex("#ff5a4e"), Hex("#ffd23f"), Hex("#4fd1ff"), Hex("#7dff6a"), Hex("#ff8af0"), Color.white };
            for (int i = 0; i < 40; i++)
            {
                var go = MeshObj("conf", fxRoot, BitMesh(cs[i % cs.Length]), lit, p, false);
                float s = Random.Range(0.08f, 0.16f);
                go.transform.localScale = new Vector3(s, s * 0.3f, s);
                var v = Random.insideUnitSphere * 5f; v.y = Mathf.Abs(v.y) * 1.3f + 4f;
                bits.Add(new Bit { t = go.transform, v = v, w = Random.insideUnitSphere * 900f, life = 0, max = Random.Range(1.2f, 1.8f), s = s, floor = -5f });
            }
        }

        void Ring(Vector3 p, Color c, float size)
        {
            var m = new Material(fxAlpha); m.SetFloat("_Soft", 2); m.SetColor("_Color", c);
            var go = MeshObj("ring", fxRoot, MeshKit.Quad, m, p, false);
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            rings.Add(new Ring { t = go.transform, m = m, life = 0, max = 0.5f, size = size, c = c });
        }

        void Float(Vector3 p, string text, Color c)
        {
            var go = new GameObject("float"); go.transform.SetParent(fxRoot, false); go.transform.position = p;
            var tm = go.AddComponent<TextMeshPro>();
            tm.font = font; if (fontOutline) tm.fontSharedMaterial = fontOutline;
            tm.text = text; tm.fontSize = 7; tm.color = c; tm.alignment = TextAlignmentOptions.Center;
            tm.textWrappingMode = TextWrappingModes.NoWrap;
            floaters.Add(new Floater { tm = tm, life = 0, p = p });
        }

        void UpdateFx(float dt)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i]; b.life += dt;
                if (b.life >= b.max || !b.t) { if (b.t) Destroy(b.t.gameObject); bits.RemoveAt(i); continue; }
                b.v += Vector3.down * 14f * dt; b.v *= 1f - 0.8f * dt;
                b.t.position += b.v * dt; b.t.Rotate(b.w * dt, Space.World);
                float k = 1f - Mathf.Clamp01((b.life - b.max * 0.6f) / (b.max * 0.4f));
                b.t.localScale = b.t.localScale.normalized * b.s * 1.732f * k;
            }
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i]; r.life += dt; float u = r.life / r.max;
                if (u >= 1) { Destroy(r.t.gameObject); Destroy(r.m); rings.RemoveAt(i); continue; }
                r.t.localScale = Vector3.one * r.size * (0.3f + u * 0.9f);
                var c = r.c; c.a *= 1 - u; r.m.SetColor("_Color", c);
            }
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i]; f.life += dt;
                if (f.life > 1f) { Destroy(f.tm.gameObject); floaters.RemoveAt(i); continue; }
                f.tm.transform.position = f.p + Vector3.up * (f.life * 1.4f);
                f.tm.transform.rotation = cam.transform.rotation;
                float s = f.life < 0.15f ? Mathf.Lerp(0.3f, 1.25f, f.life / 0.15f) : Mathf.Lerp(1.25f, 1f, (f.life - 0.15f) * 4f);
                f.tm.transform.localScale = Vector3.one * s;
                var c = f.tm.color; c.a = 1 - Mathf.Clamp01((f.life - 0.6f) / 0.4f); f.tm.color = c;
            }
            for (int i = flyers.Count - 1; i >= 0; i--)
            {
                var f = flyers[i]; f.life += dt;
                if (f.life < 0) continue;
                float u = f.life / f.dur;
                var target = CounterWorld(f.kind);
                if (u >= 1)
                {
                    Destroy(f.t.gameObject); flyers.RemoveAt(i);
                    if (f.kind == 0) { shownWood++; woodPunch = 1; } else { shownStone++; stonePunch = 1; }
                    sfx.Pop(f.kind == 0 ? shownWood : shownStone);
                    continue;
                }
                float e = u * u;
                var a = Vector3.Lerp(f.from, f.ctrl, u); var b = Vector3.Lerp(f.ctrl, target, u);
                f.t.position = Vector3.Lerp(a, b, e);
                f.t.localScale = Vector3.one * Mathf.Lerp(0.28f, 0.12f, e);
                f.t.Rotate(new Vector3(400, 300, 0) * dt);
            }
            for (int i = doomed.Count - 1; i >= 0; i--)
            {
                var d = doomed[i]; d.age += dt;
                if (!d.t) { doomed.RemoveAt(i); continue; }
                if (d.mode == 0)
                {
                    float u = Mathf.Clamp01(d.age / 0.7f);
                    d.t.rotation = Quaternion.AngleAxis(u * u * 88f, d.axis);
                    if (d.age > 0.7f) d.t.position = d.start + d.drift * (d.age - 0.7f) * 0.6f + Vector3.down * (d.age - 0.7f) * 0.5f;
                    if (d.age > 3.5f) { Destroy(d.t.gameObject); doomed.RemoveAt(i); }
                }
                else if (d.mode == 2)
                {
                    // a hut swept away: lifted by the surge, spun, carried off, then sinks
                    float lift = Mathf.Clamp01(d.age / 0.6f) * 0.5f - Mathf.Max(0, d.age - 2.5f) * 0.8f;
                    d.t.position = d.start + d.drift * d.age * 1.6f + Vector3.up * (lift + Mathf.Sin(d.age * 4f) * 0.06f);
                    d.t.rotation = Quaternion.Euler(Mathf.Sin(d.age * 3f) * 12f, d.age * 50f, Mathf.Cos(d.age * 2.6f) * 12f);
                    if (d.age > 3f) d.t.localScale = Vector3.one * Mathf.Max(0, 1 - (d.age - 3f));
                    if (d.age > 4f) { Destroy(d.t.gameObject); doomed.RemoveAt(i); }
                }
                else
                {
                    d.t.position = d.start + d.drift * d.age * 0.8f + Vector3.up * (Mathf.Sin(d.age * 3f) * 0.05f + Mathf.Max(0, Wvis - d.start.y) * 0.9f);
                    if (d.age > 3f) d.t.localScale = Vector3.one * Mathf.Max(0, 1 - (d.age - 3f));
                    if (d.age > 4f) { Destroy(d.t.gameObject); doomed.RemoveAt(i); }
                }
            }
        }

        Vector3 CounterWorld(int kind)
        {
            var rt = kind == 0 ? woodIcon : stoneIcon;
            var sp = RectTransformUtility.WorldToScreenPoint(null, rt.position);
            return cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, 5f));
        }

        // ---------------------------------------------------------------- update
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f) * simSpeed;
            clock += dt;
            if (bot) BotUpdate(dt);
            HandleInput(bot ? vpos : (Pointer.current != null ? Pointer.current.position.ReadValue() : Vector2.zero),
                        bot ? vdown : (Pointer.current != null && Pointer.current.press.isPressed), dt);
            Keys();
            switch (state)
            {
                case GameState.Title: yaw += dt * 8f; UpdateCrest(false, 0); break;
                case GameState.Day:
                    dayT -= dt;
                    if (dayT <= 3.05f && Mathf.CeilToInt(dayT) != Mathf.CeilToInt(lastTick) && dayT > 0) sfx.Tick(dayT < 1.05f);
                    lastTick = dayT;
                    UpdateCrest(false, 0);
                    if (dayT <= 0) StartWave();
                    break;
                case GameState.Tide: UpdateWave(dt); break;
                case GameState.Over:
                    overT += dt; UpdateCrest(false, 0);
                    if (overT > 1.1f) ShowOver(true);
                    break;
            }
            waterMat.SetFloat("_Amp", state == GameState.Tide ? 0.12f : 0.06f);
            waterMat.SetFloat("_Surge", state == GameState.Tide ? Mathf.Clamp01(1f - waveT / (WaveRun + WaveHold + WaveDrain)) : 0f);
            // white water: churns along the wave's travel while it runs, drifts back out while it drains
            if (state == GameState.Tide) waterFlow += dt * (waveT < WaveRun + WaveHold ? 2.6f : -1.2f);
            waterMat.SetFloat("_WaveT", state == GameState.Tide ? waveT : -1000f);
            waterMat.SetVector("_WaveDir", new Vector4(dir.x, dir.y, waterFlow, 0));
            UpdatePrediction();
            AnimateWorld(dt);
            UpdateFx(dt);
            UpdateCamera(dt);
            UpdateUI(dt);
        }

        void UpdatePrediction()
        {
            if (predDirty)
            {
                predDirty = false;
                Predict(pred, null, null);
                var g = new float[N, N];
                if (state == GameState.Day)
                    for (int x = 0; x < N; x++) for (int z = 0; z < N; z++)
                        if (pred[x, z] > Top(x, z) && !sea[x, z]) g[x, z] = pred[x, z] + 0.04f;
                BuildWater(ghostMesh, g, false, false);
                ghostT.position = Vector3.zero;
            }
            ghostMat.SetColor("_Color", new Color(0.55f, 0.85f, 1f, 0.16f + 0.1f * Mathf.Sin(clock * 5f)));
            // warning marks over huts the next wave will reach
            int k = 0;
            foreach (var h in huts)
            {
                if (h.lost || state != GameState.Day || !HutHit(h, pred)) continue;
                if (k >= warnMarks.Count)
                {
                    var go = new GameObject("Warn"); go.transform.SetParent(fxRoot, false);
                    var tm = go.AddComponent<TextMeshPro>(); tm.font = font; if (fontOutline) tm.fontSharedMaterial = fontOutline;
                    tm.text = "!"; tm.fontSize = 14; tm.color = Hex("#ff5a4e"); tm.alignment = TextAlignmentOptions.Center; tm.textWrappingMode = TextWrappingModes.NoWrap;
                    warnMarks.Add(tm);
                }
                var m = warnMarks[k++]; m.gameObject.SetActive(true);
                m.transform.position = h.t.position + Vector3.up * (1.75f + Mathf.Abs(Mathf.Sin(clock * 6f)) * 0.25f);
                m.transform.rotation = cam.transform.rotation;
                m.transform.localScale = Vector3.one * (1f + Mathf.Sin(clock * 10f) * 0.08f);
            }
            for (; k < warnMarks.Count; k++) warnMarks[k].gameObject.SetActive(false);
        }

        void AnimateWorld(float dt)
        {
            for (int x = 0; x < N; x++)
            for (int z = 0; z < N; z++)
            {
                var col = cols[x, z];
                for (int y = 0; y < col.Count; y++)
                {
                    var b = col[y];
                    if (b.fall <= 0 && b.pop <= 0) continue;
                    if (b.fall > 0)
                    {
                        b.fall = Mathf.Max(0, b.fall - dt * 9f);
                        if (b.fall == 0) { Ring(CellPos(x, z, y + 0.02f), new Color(1, 0.95f, 0.85f, 0.8f), 1.5f); if (Random.value < 0.5f) Bits(CellPos(x, z, y + 0.1f), Hex("#fff3dc"), 2, 1.5f); }
                    }
                    else b.pop = Mathf.Max(0, b.pop - dt * 4f);
                    b.t.localPosition = CellPos(x, z, y + 0.5f + b.fall);
                    float sq = b.fall > 0 ? 0 : Mathf.Sin(b.pop * Mathf.PI) * 0.18f;
                    b.t.localScale = new Vector3(0.995f + sq, 0.995f - sq, 0.995f + sq);
                }
                var f = feat[x, z];
                if (f != null && f.t)
                {
                    f.t.localPosition = CellPos(x, z, Top(x, z));
                    if (f.kind == FK.Log || f.kind == FK.Pebble || f.kind == FK.Chest) f.t.localPosition += Vector3.up * (Mathf.Sin(clock * 3f + x + z) * 0.03f);
                    float sh = f.shake; f.shake = Mathf.Max(0, f.shake - dt * 5f);
                    float pop = f.pop; f.pop = Mathf.Max(0, f.pop - dt * 3f);
                    float s = 1f - pop * pop + Mathf.Sin(pop * Mathf.PI) * 0.15f;
                    f.t.localScale = new Vector3(1 + sh * 0.12f, 1 - sh * 0.08f, 1 + sh * 0.12f) * Mathf.Max(0.01f, s);
                    f.t.localRotation = Quaternion.Euler(Mathf.Sin(clock * 50f) * sh * 6f, 0, Mathf.Cos(clock * 43f) * sh * 6f);
                }
            }
            for (int i = 0; i < huts.Count; i++)
            {
                var h = huts[i]; if (h.vill == null) continue;
                bool danger = !h.lost && state == GameState.Day && HutHit(h, pred);
                for (int j = 0; j < 2; j++)
                {
                    var v = h.vill[j]; if (!v) continue;
                    float hop;
                    if (h.lost) hop = Mathf.Abs(Mathf.Sin(clock * 14f + j)) * 0.12f;
                    else if (state == GameState.Day && bannerT < 1.6f) hop = Mathf.Abs(Mathf.Sin(clock * 10f + j * 1.3f + i)) * 0.25f;
                    else if (danger) hop = Mathf.Abs(Mathf.Sin(clock * 12f + j + i)) * 0.1f;
                    else hop = Mathf.Abs(Mathf.Sin(clock * 3f + j * 1.7f + i)) * 0.03f;
                    v.localPosition = new Vector3(j == 0 ? -0.33f : 0.33f, hop, -0.4f);
                    v.localRotation = Quaternion.Euler(0, Mathf.Sin(clock * 1.3f + j * 2f + i) * 25f, danger ? Mathf.Sin(clock * 20f) * 8f : 0);
                }
            }
        }

        void UpdateCamera(float dt)
        {
            float asp = cam.aspect; float vf = cam.fieldOfView * Mathf.Deg2Rad;
            float hf = 2f * Mathf.Atan(Mathf.Tan(vf / 2f) * asp);
            float r = 2.5f;
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++)
                if (!sea[x, z] && Top(x, z) > 0) r = Mathf.Max(r, Mathf.Max(Mathf.Abs(x - C), Mathf.Abs(z - C)));
            if (state == GameState.Title) r = 6f;
            zoomR = Mathf.Lerp(zoomR, r, 1f - Mathf.Exp(-dt * 1.2f));
            float half = zoomR + 1.7f;
            float d = Mathf.Max(half / Mathf.Tan(hf / 2f), (half + 2.2f) / Mathf.Tan(vf / 2f));
            var target = new Vector3(0, 1.4f, 0);
            var rot = Quaternion.Euler(50f, yaw, 0);
            var pos = target + rot * Vector3.back * d;
            shake = Mathf.Max(0, shake - dt * 1.5f);
            pos += (Vector3)(Random.insideUnitCircle * shake * 0.35f);
            cam.transform.SetPositionAndRotation(pos, rot);
            cam.transform.position += cam.transform.up * (asp < 1 ? 0.6f : 0.2f);
        }

        // ---------------------------------------------------------------- input
        void Keys()
        {
            var k = Keyboard.current; if (k == null) return;
            if (k.spaceKey.wasPressedThisFrame) { if (state == GameState.Day) TideNow(); else if (state == GameState.Title) StartGame(); }
            if (k.digit1Key.wasPressedThisFrame) SelectTool(BT.Wood);
            if (k.digit2Key.wasPressedThisFrame) SelectTool(BT.Stone);
            if (k.escapeKey.wasPressedThisFrame) tool = null;
            if (k.rKey.wasPressedThisFrame) StartGame();
        }

        void HandleInput(Vector2 pos, bool down, float dt)
        {
            if (down && !wasDown) OnPress(pos);
            else if (down && wasDown) OnHold(pos, dt);
            else if (!down && wasDown) ReleaseStroke();
            wasDown = down;
        }

        bool Over(Image img, Vector2 pos) => img && img.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(img.rectTransform, pos, null);

        void OnPress(Vector2 pos)
        {
            mode = Mode.None;
            if (state == GameState.Title) { StartGame(); return; }
            if (state == GameState.Over) { if (overT > 1.4f) StartGame(); return; }
            if (Over(woodBtn, pos)) { SelectTool(BT.Wood); return; }
            if (Over(stoneBtn, pos)) { SelectTool(BT.Stone); return; }
            if (Over(tideBtn, pos)) { TideNow(); return; }
            var ray = cam.ScreenPointToRay(pos);
            if (state == GameState.Day && Physics.Raycast(ray, out var hit, 300f))
            {
                var tag = hit.collider.GetComponent<Tag>();
                if (tag != null && tag.f != null && tag.f.kind != FK.Hut) { mode = Mode.Chop; chopTarget = tag.f; Chop(tag.f); chopTimer = 0.2f; return; }
                if (tag != null && tool != null) { mode = Mode.Build; StartStroke(); lastCell = new Vector2Int(tag.x, tag.z); strokeY = Top(tag.x, tag.z); if (tag.f == null) TryPlace(tag.x, tag.z); else stroke.Add(tag.x * 100 + tag.z); return; }
            }
            if (state == GameState.Day && tool != null && PlaneCell(ray, 0f, out var c)) { mode = Mode.Build; StartStroke(); lastCell = c; strokeY = Top(c.x, c.y); TryPlace(c.x, c.y); return; }
            // no block picked: dragging turns the island
            mode = Mode.Rotate; lastX = pos.x;
        }

        void StartStroke() { stroke.Clear(); combo = 0; deniedThisStroke = false; }

        bool PlaneCell(Ray ray, float py, out Vector2Int c)
        {
            c = default;
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return false;
            float t = (py - ray.origin.y) / ray.direction.y; if (t < 0) return false;
            var p = ray.origin + ray.direction * t;
            int x = Mathf.RoundToInt(p.x + C), z = Mathf.RoundToInt(p.z + C);
            if (!In(x, z)) return false;
            c = new Vector2Int(x, z); return true;
        }

        void OnHold(Vector2 pos, float dt)
        {
            if (state != GameState.Day && mode != Mode.Rotate) { mode = Mode.None; return; }
            switch (mode)
            {
                case Mode.Chop:
                    chopTimer -= dt;
                    if (chopTarget == null || chopTarget.t == null || feat[chopTarget.x, chopTarget.z] != chopTarget) { mode = Mode.None; break; }
                    if (chopTimer <= 0)
                    {
                        var ray = cam.ScreenPointToRay(pos);
                        if (Physics.Raycast(ray, out var hit, 300f) && hit.collider.GetComponent<Tag>()?.f == chopTarget) Chop(chopTarget);
                        chopTimer = 0.2f;
                    }
                    break;
                case Mode.Build:
                    // a stroke slides over the horizontal plane at the height where it started, so tall walls never hide cells
                    if (!PlaneCell(cam.ScreenPointToRay(pos), strokeY, out var c) || c == lastCell) break;
                    int x0 = lastCell.x, z0 = lastCell.y, x1 = c.x, z1 = c.y;
                    int dx = Mathf.Abs(x1 - x0), dz = Mathf.Abs(z1 - z0), sx = x0 < x1 ? 1 : -1, sz = z0 < z1 ? 1 : -1, err = dx - dz;
                    int guard = 0;
                    while ((x0 != x1 || z0 != z1) && guard++ < 40)
                    {
                        int e2 = 2 * err;
                        if (e2 > -dz) { err -= dz; x0 += sx; }
                        else if (e2 < dx) { err += dx; z0 += sz; }
                        TryPlace(x0, z0);
                    }
                    lastCell = c;
                    break;
                case Mode.Rotate:
                    yaw += (pos.x - lastX) / Mathf.Max(1, Screen.width) * 200f;
                    lastX = pos.x;
                    break;
            }
        }

        void ReleaseStroke() { mode = Mode.None; chopTarget = null; }

        // ---------------------------------------------------------------- bot
        /// Plans where to stack blocks: follow the water's path back from each hut it reaches and raise the cell it came through.
        public List<Vector2Int> PlanDefense(int budget)
        {
            var extra = new int[N, N]; var w = new float[N, N]; var par = new int[N, N];
            var plan = new List<Vector2Int>();
            for (int it = 0; it < 60 && plan.Count < budget; it++)
            {
                Predict(w, extra, par);
                Feature hit = null;
                foreach (var h in huts) if (!h.lost && HutHit(h, w, extra)) { hit = h; break; }
                if (hit == null) break;
                int p = par[hit.x, hit.z]; Vector2Int pick = new Vector2Int(-1, -1);
                int guard = 0;
                while (p >= 0 && guard++ < 50)
                {
                    int px = p / 100, pz = p % 100;
                    var f = feat[px, pz];
                    if ((f == null || (f.kind != FK.Hut)) && f == null && Top(px, pz) + extra[px, pz] < MaxH) { pick = new Vector2Int(px, pz); break; }
                    p = par[px, pz];
                }
                if (pick.x < 0) break;
                extra[pick.x, pick.y]++; plan.Add(pick);
            }
            return plan;
        }

        bool HitsColumn(Vector3 world, int x, int z, Feature f)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0 || sp.x < 0 || sp.y < 0 || sp.x > Screen.width || sp.y > Screen.height * 0.8f || sp.y < Screen.height * 0.2f) return false;
            if (!Physics.Raycast(cam.ScreenPointToRay(sp), out var hit, 300f)) return false;
            var tag = hit.collider.GetComponent<Tag>(); if (tag == null) return false;
            if (f != null) return tag.f == f;
            return tag.f == null && tag.x == x && tag.z == z && hit.normal.y > 0.5f;
        }

        void BotRotate()
        {
            float y = Screen.height * 0.75f, x0 = Screen.width * 0.25f, x1 = Screen.width * 0.6f;
            if (tool != null) TapUI(tool == BT.Wood ? woodBtn : stoneBtn);
            botQ.Enqueue(new BotStep { screenFixed = true, screen = new Vector2(x0, y), down = false, wait = 0.1f });
            for (int i = 0; i <= 8; i++) botQ.Enqueue(new BotStep { screenFixed = true, screen = new Vector2(Mathf.Lerp(x0, x1, i / 8f), y), down = true, wait = 0.03f });
            botQ.Enqueue(new BotStep { screenFixed = true, screen = new Vector2(x1, y), down = false, wait = 0.2f });
        }

        void TapUI(Image img) { var sp = RectTransformUtility.WorldToScreenPoint(null, img.rectTransform.position); Tap(sp, 0.12f); }

        void BotUpdate(float dt)
        {
            if (botWait > 0) { botWait -= dt; return; }
            if (botQ.Count > 0)
            {
                var s = botQ.Dequeue();
                vpos = s.screenFixed ? s.screen : (Vector2)cam.WorldToScreenPoint(s.world);
                vdown = s.down; botWait = s.wait * botPace;
                return;
            }
            vdown = false;
            switch (state)
            {
                case GameState.Title: Tap(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 0.3f); return;
                case GameState.Over: if (overT > 2.2f) Tap(new Vector2(Screen.width * 0.5f, Screen.height * 0.4f), 0.3f); return;
                case GameState.Tide: return;
            }
            int blocks = wood + stone;
            var plan = PlanDefense(blocks);
            var full = PlanDefense(99);
            int need = full.Count;
            // build when there is a plan we can afford a part of; otherwise gather
            if (plan.Count > 0 && (blocks >= need || blocks >= 6 || dayT < 7f))
            {
                // pick the block: stone for the front, wood otherwise
                BT want = wood >= plan.Count || stone == 0 ? BT.Wood : BT.Stone;
                if (tool != want) { TapUI(want == BT.Wood ? woodBtn : stoneBtn); return; }
                // place on the first visible planned cell, then continue as a stroke over neighbours in the plan
                Vector2Int first = new Vector2Int(-1, -1);
                foreach (var c in plan) if (HitsColumn(CellPos(c.x, c.y, Top(c.x, c.y) - 0.02f), c.x, c.y, null)) { first = c; break; }
                if (first.x < 0) { BotRotate(); return; }
                int lv = Top(first.x, first.y);
                var stroke2 = new List<Vector2Int> { first };
                var cur = first;
                for (int g = 0; g < 8; g++)
                {
                    bool found = false;
                    foreach (var c in plan)
                        if (!stroke2.Contains(c) && Top(c.x, c.y) == lv && Mathf.Abs(c.x - cur.x) + Mathf.Abs(c.y - cur.y) == 1) { stroke2.Add(c); cur = c; found = true; break; }
                    if (!found) break;
                }
                stroke2 = stroke2.GetRange(0, Mathf.Min(stroke2.Count, tool == BT.Wood ? wood : stone));
                if (stroke2.Count == 0) { TapUI(tool == BT.Wood ? stoneBtn : woodBtn); return; }
                var p0 = CellPos(first.x, first.y, lv - 0.02f);
                botQ.Enqueue(new BotStep { world = p0, down = false, wait = 0.2f });
                botQ.Enqueue(new BotStep { world = p0, down = true, wait = 0.12f });
                for (int i = 1; i < stroke2.Count; i++)
                {
                    var a = CellPos(stroke2[i - 1].x, stroke2[i - 1].y, lv - 0.02f); var b = CellPos(stroke2[i].x, stroke2[i].y, lv - 0.02f);
                    botQ.Enqueue(new BotStep { world = Vector3.Lerp(a, b, 0.5f), down = true, wait = 0.06f });
                    botQ.Enqueue(new BotStep { world = b, down = true, wait = 0.1f });
                }
                var last = stroke2[stroke2.Count - 1];
                botQ.Enqueue(new BotStep { world = CellPos(last.x, last.y, lv - 0.02f), down = false, wait = 0.2f });
                return;
            }
            var f = NearestFeature();
            if (f != null && (blocks < need + 3 || blocks < 14)) { ChopFeature(f); return; }
            if (f == null && AnyFeature() && blocks < need) { BotRotate(); return; }
            if (botSkip && dayT > 1f && dayLen - dayT > 3f && need == 0) { TapUI(tideBtn); return; }
            if (need > 0 && blocks > 0) { return; }
        }

        void Tap(Vector2 sp, float hold)
        {
            botQ.Enqueue(new BotStep { screenFixed = true, screen = sp, down = false, wait = 0.15f });
            botQ.Enqueue(new BotStep { screenFixed = true, screen = sp, down = true, wait = hold });
            botQ.Enqueue(new BotStep { screenFixed = true, screen = sp, down = false, wait = 0.2f });
        }

        bool AnyFeature() { for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) { var f = feat[x, z]; if (f != null && f.kind != FK.Hut && f.kind != FK.Sapling) return true; } return false; }

        Feature NearestFeature()
        {
            Feature best = null; float bd = 1e9f;
            for (int x = 0; x < N; x++) for (int z = 0; z < N; z++)
            {
                var f = feat[x, z]; if (f == null || f.kind == FK.Hut || f.kind == FK.Sapling || !f.t) continue;
                float d = Mathf.Abs(x - C) + Mathf.Abs(z - C) + (f.kind == FK.Log || f.kind == FK.Pebble ? -1.5f : 0) + (f.kind == FK.Chest ? -4f : 0);
                if (pred[x, z] > Top(x, z)) d -= 3f;
                if (d < bd && HitsColumn(f.t.position + Vector3.up * (f.kind == FK.Tree || f.kind == FK.Palm ? 0.8f : 0.3f), x, z, f)) { bd = d; best = f; }
            }
            return best;
        }

        void ChopFeature(Feature f)
        {
            var p = f.t.position + Vector3.up * (f.kind == FK.Tree || f.kind == FK.Palm ? 0.8f : 0.3f);
            botQ.Enqueue(new BotStep { world = p, down = false, wait = 0.25f });
            botQ.Enqueue(new BotStep { world = p, down = true, wait = 0.2f * f.hp + 0.1f });
            botQ.Enqueue(new BotStep { world = p, down = false, wait = 0.15f });
        }

        // ---------------------------------------------------------------- UI
        void BuildUI()
        {
            var cgo = new GameObject("Canvas"); cgo.transform.SetParent(transform, false);
            canvas = cgo.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            scaler = cgo.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = 0f;
            cgo.AddComponent<GraphicRaycaster>();
            if (FindFirstObjectByType<EventSystem>() == null) { var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>(); }
            uiRoot = (RectTransform)cgo.transform;
            var white = Color.white; var ink = Hex("#14324a");
            var top = new Vector2(0.5f, 1f); var bottom = new Vector2(0.5f, 0f);

            tideLbl = UIKit.Text("Tide", uiRoot, "WAVE 1", 76, white, new Vector2(0, 1), new Vector2(190, -105), new Vector2(360, 100), true, TextAlignmentOptions.Left);
            bestLbl = UIKit.Text("Best", uiRoot, "SAVED 0", 40, Hex("#fff3c4"), new Vector2(0, 1), new Vector2(190, -170), new Vector2(360, 60), true, TextAlignmentOptions.Left);

            var pill = UIKit.Img("TimerPill", uiRoot, UIKit.Rounded, new Color(0.06f, 0.2f, 0.32f, 0.55f), top, new Vector2(170, -110), new Vector2(560, 104));
            timerFill = UIKit.Img("Fill", pill.transform, UIKit.Rounded, Hex("#4fd1ff"), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(540, 84));
            timerFill.rectTransform.pivot = new Vector2(0, 0.5f); timerFill.rectTransform.anchoredPosition = new Vector2(10, 0);
            timerLbl = UIKit.Text("TimerLbl", pill.transform, "WAVE IN 20", 54, white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 90));
            hutLbl = UIKit.Text("HutLbl", uiRoot, "ALL HUTS SAFE", 54, Hex("#9dff8a"), top, new Vector2(170, -200), new Vector2(560, 60));

            hintLbl = UIKit.Text("Hint", uiRoot, "", 50, white, bottom, new Vector2(0, 380), new Vector2(1000, 80));
            bannerLbl = UIKit.Text("Banner", uiRoot, "", 120, Hex("#fff36b"), new Vector2(0.5f, 0.5f), new Vector2(0, 380), new Vector2(1060, 160));
            bannerRt = bannerLbl.rectTransform;

            woodGlow = UIKit.Img("WoodGlow", uiRoot, UIKit.Rounded, Hex("#fff36b"), new Vector2(0.5f, 0f), new Vector2(-330, 170), new Vector2(316, 196));
            stoneGlow = UIKit.Img("StoneGlow", uiRoot, UIKit.Rounded, Hex("#fff36b"), new Vector2(0.5f, 0f), new Vector2(-20, 170), new Vector2(316, 196));
            woodBtn = Button("WoodBtn", new Vector2(-330, 170), Hex("#c98a4b"), "WOOD", out woodCnt, out woodIcon, cWood, out woodCap);
            stoneBtn = Button("StoneBtn", new Vector2(-20, 170), Hex("#8c96a6"), "STONE", out stoneCnt, out stoneIcon, cStone, out stoneCap);
            tideBtn = UIKit.Img("TideBtn", uiRoot, UIKit.Rounded, Hex("#2b8fe0"), bottom, new Vector2(320, 170), new Vector2(280, 170));
            tideBtnLbl = UIKit.Text("TideBtnLbl", tideBtn.transform, "WAVE\nNOW", 52, white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 150));
            tideBtnLbl.lineSpacing = -18;

            // title
            titleGroup = UIKit.Rect("Title", uiRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080, 1920));
            UIKit.Stretch(titleGroup);
            dim = UIKit.Img("Dim", titleGroup, UIKit.VGrad, new Color(0.02f, 0.12f, 0.25f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080, 1920));
            UIKit.Stretch(dim.rectTransform); dim.rectTransform.localScale = new Vector3(1, -1, 1);
            titleLbl = UIKit.Text("Logo", titleGroup, "CUBE COVE", 170, Hex("#fff36b"), top, new Vector2(0, -330), new Vector2(1060, 220));
            subLbl = UIKit.Text("Sub", titleGroup, "Chop. Build. Save the village!", 54, white, top, new Vector2(0, -470), new Vector2(1060, 80));
            tapLbl = UIKit.Text("Tap", titleGroup, "TAP TO PLAY", 72, white, bottom, new Vector2(0, 360), new Vector2(1000, 110));

            // game over
            overGroup = UIKit.Rect("Over", uiRoot, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080, 1920));
            UIKit.Stretch(overGroup);
            overPanel = UIKit.Img("Panel", overGroup, UIKit.Rounded, new Color(0.05f, 0.18f, 0.3f, 0.82f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(860, 680));
            overTitle = UIKit.Text("OverTitle", overPanel.transform, "FLOODED!", 130, Hex("#ff8a7a"), new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(800, 160));
            overBody = UIKit.Text("OverBody", overPanel.transform, "", 58, white, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(820, 260));
            overBody.lineSpacing = 10;
            overTap = UIKit.Text("OverTap", overPanel.transform, "TAP TO PLAY AGAIN", 54, Hex("#fff36b"), new Vector2(0.5f, 0f), new Vector2(0, 90), new Vector2(800, 80));

            var cgo2 = new GameObject("BotCursor", typeof(RectTransform)); cgo2.transform.SetParent(uiRoot, false);
            cursorRing = UIKit.Img("Ring", cgo2.transform, UIKit.Ring, new Color(1, 1, 1, 0.9f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 110));
            cursorImg = UIKit.Img("Dot", cgo2.transform, UIKit.Circle, new Color(1, 1, 1, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70, 70));
            ((RectTransform)cgo2.transform).anchorMin = ((RectTransform)cgo2.transform).anchorMax = Vector2.zero;
            ShowOver(false);
        }

        Image Button(string name, Vector2 pos, Color c, string caption, out TextMeshProUGUI count, out RectTransform icon, Color iconCol, out TextMeshProUGUI cap)
        {
            var b = UIKit.Img(name, uiRoot, UIKit.Rounded, c, new Vector2(0.5f, 0f), pos, new Vector2(290, 170));
            var ic = UIKit.Img("Icon", b.transform, UIKit.Rounded, Tint(iconCol, 0.12f), new Vector2(0.5f, 0.5f), new Vector2(-72, 18), new Vector2(84, 84));
            UIKit.Img("IconTop", ic.transform, UIKit.Rounded, Tint(iconCol, 0.25f), new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(84, 30));
            icon = ic.rectTransform;
            count = UIKit.Text("Count", b.transform, "0", 78, Color.white, new Vector2(0.5f, 0.5f), new Vector2(50, 18), new Vector2(150, 100));
            cap = UIKit.Text("Caption", b.transform, caption, 36, new Color(1, 1, 1, 0.92f), new Vector2(0.5f, 0f), new Vector2(0, 34), new Vector2(270, 50));
            return b;
        }

        void ShowTitle(bool on) { titleGroup.gameObject.SetActive(on); }
        void ShowOver(bool on) { overGroup.gameObject.SetActive(on); }

        void Hint(string key, string text) { hintKey = key; hintLbl.text = text; hintT = 0; }


        void UpdateUI(float dt)
        {
            scaler.matchWidthOrHeight = Screen.width > Screen.height ? 1f : 0f;
            bool playing = state == GameState.Day || state == GameState.Tide;
            tideLbl.gameObject.SetActive(state != GameState.Title); bestLbl.gameObject.SetActive(state != GameState.Title);
            timerLbl.transform.parent.gameObject.SetActive(playing); hutLbl.gameObject.SetActive(state == GameState.Day);
            bool hud = state != GameState.Title;
            woodBtn.gameObject.SetActive(hud); stoneBtn.gameObject.SetActive(hud); tideBtn.gameObject.SetActive(hud);
            woodGlow.gameObject.SetActive(hud && tool == BT.Wood); stoneGlow.gameObject.SetActive(hud && tool == BT.Stone);
            tideLbl.text = "WAVE " + Mathf.Max(1, state == GameState.Over ? wave : wave + 1);
            bestLbl.text = "SAVED " + saved + "   BEST " + best;
            if (state == GameState.Day)
            {
                timerLbl.text = "WAVE IN " + Mathf.CeilToInt(Mathf.Max(0, dayT));
                timerFill.rectTransform.sizeDelta = new Vector2(540f * Mathf.Clamp01(dayT / dayLen), 84);
                timerFill.color = dayT < 4f ? Color.Lerp(Hex("#ff6a5a"), Hex("#ffb35a"), Mathf.PingPong(clock * 4f, 1)) : Hex("#4fd1ff");
                int danger = HutsInDanger();
                hutLbl.text = danger == 0 ? "ALL HUTS SAFE" : danger == 1 ? "1 HUT IN DANGER!" : danger + " HUTS IN DANGER!";
                hutLbl.color = danger > 0 ? Color.Lerp(Hex("#ff6a5a"), Color.white, Mathf.PingPong(clock * 3f, 1) * 0.4f) : Hex("#9dff8a");
                hutLbl.rectTransform.localScale = Vector3.one * (danger > 0 ? 1f + Mathf.Sin(clock * 8f) * 0.05f : 1f);
            }
            else if (state == GameState.Tide)
            {
                timerLbl.text = waveT < WaveRun ? "HERE IT COMES!" : "WAVE " + (wave + 1) + " DONE";
                timerFill.rectTransform.sizeDelta = new Vector2(540f * Mathf.Clamp01(waveT / WaveRun), 84);
                timerFill.color = Hex("#2b8fe0");
            }
            if (flyers.Count == 0) { shownWood = wood; shownStone = stone; }
            woodCnt.text = Mathf.Max(0, shownWood).ToString(); stoneCnt.text = Mathf.Max(0, shownStone).ToString();
            woodPunch = Mathf.Max(0, woodPunch - dt * 4f); stonePunch = Mathf.Max(0, stonePunch - dt * 4f);
            float wsel = tool == BT.Wood ? 1 : 0, ssel = tool == BT.Stone ? 1 : 0;
            woodBtn.rectTransform.localScale = Vector3.one * (1f + woodPunch * 0.12f + wsel * 0.06f);
            stoneBtn.rectTransform.localScale = Vector3.one * (1f + stonePunch * 0.12f + ssel * 0.06f);
            woodGlow.rectTransform.localScale = woodBtn.rectTransform.localScale * (1f + Mathf.Sin(clock * 6f) * 0.015f);
            stoneGlow.rectTransform.localScale = stoneBtn.rectTransform.localScale * (1f + Mathf.Sin(clock * 6f) * 0.015f);
            woodBtn.color = tool == BT.Wood ? Hex("#e89c4f") : Hex("#8a6a4c");
            stoneBtn.color = tool == BT.Stone ? Hex("#a7b3c6") : Hex("#6b7380");
            woodCap.text = tool == BT.Wood ? "BUILDING" : "WOOD"; stoneCap.text = tool == BT.Stone ? "BUILDING" : "STONE";
            tideBtn.color = state == GameState.Day ? Hex("#2b8fe0") : Hex("#4a6a85");
            hintT += dt;
            hintLbl.alpha = string.IsNullOrEmpty(hintLbl.text) ? 0 : Mathf.Clamp01(hintT * 4f) * (hintT > 7f ? Mathf.Clamp01(8f - hintT) : 1f);
            hintLbl.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(clock * 5f) * 0.03f);
            bannerT += dt;
            bannerLbl.gameObject.SetActive(bannerT < 1.8f);
            if (bannerT < 1.8f)
            {
                float s = bannerT < 0.2f ? Mathf.Lerp(0.2f, 1.15f, bannerT / 0.2f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((bannerT - 0.2f) * 5f));
                bannerRt.localScale = Vector3.one * s * 0.85f;
                bannerLbl.alpha = Mathf.Clamp01((1.8f - bannerT) * 3f);
            }
            if (state == GameState.Title) { tapLbl.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(clock * 4f) * 0.06f); titleLbl.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(clock * 1.5f) * 2f); }
            if (state == GameState.Over && overGroup.gameObject.activeSelf)
            {
                float u = Mathf.Clamp01((overT - 1.1f) * 4f);
                overPanel.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, u * (2 - u));
                overTap.alpha = overT > 1.4f ? 0.6f + 0.4f * Mathf.Sin(clock * 5f) : 0;
            }
            var cur = cursorImg.transform.parent as RectTransform;
            bool showCur = bot && botCursor && state != GameState.Title;
            cur.gameObject.SetActive(showCur);
            if (showCur)
            {
                float k = uiRoot.rect.width / Mathf.Max(1, Screen.width);
                cur.anchoredPosition = vpos * k;
                cursorImg.rectTransform.localScale = Vector3.one * (vdown ? 0.8f : 1f);
                cursorRing.color = new Color(1, 1, 1, vdown ? 0.95f : 0.5f);
                cursorRing.rectTransform.localScale = Vector3.one * (vdown ? 0.9f : 1.15f);
            }
        }

        // ---------------------------------------------------------------- test hooks
        public bool TryPlaceFresh(int x, int z) { if (tool == null) tool = BT.Wood; StartStroke(); return TryPlace(x, z); }
        public void Give(int w, int s) { wood += w; stone += s; shownWood = wood; shownStone = stone; }
        public string StateLine()
        {
            int feats = 0; for (int x = 0; x < N; x++) for (int z = 0; z < N; z++) if (feat[x, z] != null) feats++;
            string hs = ""; foreach (var h in huts) hs += (h.lost ? "x" : HutHit(h, pred) ? "!" : "o") + "(" + h.x + "," + h.z + "@" + Top(h.x, h.z) + ")";
            return state + " wave=" + (wave + 1) + " H=" + H.ToString("0.00") + " dir=" + DirName(dir) + (dir2 != Vector2Int.zero ? "+" + DirName(dir2) : "") +
                " day=" + dayT.ToString("0.0") + " wood=" + wood + " stone=" + stone + " tool=" + (tool?.ToString() ?? "none") + " placed=" + placedTotal +
                " chopped=" + choppedTotal + " feats=" + feats + " huts=" + hs + " saved=" + saved + " need=" + PlanDefense(99).Count + " best=" + best + " clock=" + clock.ToString("0.0");
        }
    }
}
