#if UNITY_EDITOR && SATURA_SPACE
using System.Collections;
using SaturaSpace;
using UnityEngine;

namespace Cove
{
    public static class CoveHandles
    {
        static Game G => Game.I;

        [SaturaHandle("Starts a run from the title or game over")]
        public static string StartGame() { G.StartGame(); return G.StateLine(); }

        [SaturaHandle("Autopilot on/off: chops, builds a ring wall around the hut, calls the tide early (skip)")]
        public static string Bot(bool on, bool skip) { G.bot = on; G.botSkip = skip; return G.StateLine(); }

        [SaturaHandle("Bot pace multiplier on waits (1 normal, 1.5 slower) and cursor visibility")]
        public static string BotStyle(float pace, bool cursor) { G.botPace = pace; G.botCursor = cursor; return G.StateLine(); }

        [SaturaHandle("State line")]
        public static string State() => G.StateLine();

        [SaturaHandle("Calls the wave now")]
        public static string TideNow() { G.TideNow(); return G.StateLine(); }

        [SaturaHandle("Gives wood and stone")]
        public static string Give(int w, int s) { G.Give(w, s); return G.StateLine(); }

        [SaturaHandle("Selects a tool: Wood, Stone or none")]
        public static string Tool(string t) { G.tool = t == "Wood" ? BT.Wood : t == "Stone" ? BT.Stone : (BT?)null; return G.StateLine(); }

        [SaturaHandle("Places a block on column x,z (fresh stroke)")]
        public static string Place(int x, int z) { var ok = G.TryPlaceFresh(x, z); return ok + " " + G.StateLine(); }

        [SaturaHandle("Sets simulation speed")]
        public static string Speed(float k) { Game.simSpeed = k; return G.StateLine(); }

        [SaturaHandle("Sets camera yaw")]
        public static string Yaw(float y) { G.yaw = y; return G.StateLine(); }

        [SaturaHandle("New island with seed (title state)")]
        public static string Seed(int s) { G.NewIsland(s); return G.StateLine(); }

        [SaturaHandle("Waits game seconds or until the state matches (Title, Day, Tide, Over or any)")]
        public static IEnumerator Wait(float seconds, string until)
        {
            float end = Game.clock + seconds;
            while (Game.clock < end)
            {
                if (until != "any" && G.state.ToString() == until) break;
                yield return null;
            }
            yield return G.StateLine();
        }

        [SaturaHandle("Starts recording frames to dir at fps and size")]
        public static string RecStart(string dir, int fps, int w, int h) { FrameRecorder.Begin(dir, fps, w, h); return "rec " + dir; }

        [SaturaHandle("Stops recording, returns frame count")]
        public static int RecStop() => FrameRecorder.End();
    }
}
#endif
