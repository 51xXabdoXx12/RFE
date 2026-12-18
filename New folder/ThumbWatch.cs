// ============================================================================================================
//  ThumbWatch.cs (v1, 17/12/2026) — players' games: are the item and character pictures being made?
//
//  Ahmed 17/12: in the bag (inventory) and the trade screen some items show NO picture and the hero stands crumpled;
//  it came all of a sudden. ScreenCheck (round 11) showed every armour of the bags and markets HAS its model on the
//  PCs (only crafted weapons were listed — they are made from pieces, no model name, a false alarm now skipped), and no
//  hero body out of range. So the models are there: the pictures themselves are not made. The game makes each picture
//  by rendering the item / character in an offscreen scene (ThumbnailCacheManager -> the engine's ThumbnailCreatorView
//  -> OnThumbnailRenderComplete). This watches that pipe:
//  - every picture asked for (CreateTexture: from the cache, a new render, or REFUSED by every cache);
//  - every render that came back, and the ones that came back EMPTY (no texture);
//  - renders still waiting after 15 s (the engine queue stuck), with the items they were for;
//  and tells the server (Guards line "pictures: ...") once per 5 minutes when something is wrong, with the engine's own
//  count of pending renders and its graphics-memory estimate, so the cause is seen: queue stuck / renders failing /
//  graphics memory full / a cache refusing an item kind.
//  Read only: the game's pictures are not changed.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace Aurelion.Core
{
    public static class ThumbWatch
    {
        public const string Version = "1";
        static bool patched; static int tries; static DateTime nextTry = DateTime.MinValue, nextTell = DateTime.MinValue, nextLook = DateTime.MinValue;
        static readonly object gate = new object();
        static readonly Dictionary<string, KeyValuePair<DateTime, string>> waiting = new Dictionary<string, KeyValuePair<DateTime, string>>(StringComparer.Ordinal);
        static int asked, fromCache, newRenders, refused, done, empty;
        static readonly List<string> refusedWhat = new List<string>(), emptyWhat = new List<string>();
        static PropertyInfo pRender, pItem, pValid, pNew, pExisting; static FieldInfo fValid, fNew, fExisting, fTex;
        static MethodInfo mPending, mGpu;

        public static void Retry(Harmony h)
        {
            if (patched || h == null || tries > 30 || DateTime.UtcNow < nextTry) return;
            nextTry = DateTime.UtcNow.AddSeconds(10); tries++;
            var t = AccessTools.TypeByName("TaleWorlds.MountAndBlade.View.Tableaus.ThumbnailCacheManager");
            if (t == null) return;
            patched = true;
            try
            {
                var ct = AccessTools.Method(t, "CreateTexture");
                var rc = AccessTools.Method(t, "OnThumbnailRenderComplete");
                mPending = AccessTools.Method(t, "GetNumberOfPendingRequests");
                var u = AccessTools.TypeByName("TaleWorlds.Engine.Utilities");
                mGpu = u == null ? null : AccessTools.Method(u, "GetCurrentEstimatedGPUMemoryCostMB", Type.EmptyTypes);
                if (ct == null || rc == null) { Log.W("ThumbWatch v" + Version + ": the game's picture maker not as expected — off"); return; }
                h.Patch(ct, null, new HarmonyMethod(typeof(ThumbWatch).GetMethod("CreatePost")));
                h.Patch(rc, new HarmonyMethod(typeof(ThumbWatch).GetMethod("DonePre")));
                Log.W("ThumbWatch v" + Version + ": on (item and character pictures: asked / made / refused / empty / stuck)");
            }
            catch (Exception e) { Log.W("ThumbWatch: " + (e.InnerException ?? e).Message); }
        }

        static string What(object data)
        {
            try
            {
                if (pItem == null) pItem = AccessTools.Property(data.GetType(), "ItemObject");
                var it = pItem == null ? null : pItem.GetValue(data, null) as TaleWorlds.Core.ItemObject;
                if (it != null) return it.StringId;
            }
            catch { }
            return data.GetType().Name.Replace("ThumbnailCreationData", "").Replace("CreationData", "");
        }
        static bool B(object o, string name, ref FieldInfo f)
        {
            try { if (f == null) f = AccessTools.Field(o.GetType(), name); return f != null && (bool)f.GetValue(o); } catch { return false; }
        }

        public static void CreatePost(object thumbnailCreationData, object __result)
        {
            try
            {
                if (thumbnailCreationData == null) return;
                lock (gate)
                {
                    asked++;
                    if (__result == null || !B(__result, "IsValid", ref fValid))
                    {
                        refused++; var w = What(thumbnailCreationData);
                        if (refusedWhat.Count < 8 && !refusedWhat.Contains(w)) refusedWhat.Add(w);
                        return;
                    }
                    if (B(__result, "UsingExistingTexture", ref fExisting)) { fromCache++; return; }
                    if (B(__result, "CreatedNewTexture", ref fNew))
                    {
                        newRenders++;
                        if (pRender == null) pRender = AccessTools.Property(thumbnailCreationData.GetType(), "RenderId");
                        var id = pRender == null ? null : pRender.GetValue(thumbnailCreationData, null) as string;
                        if (!string.IsNullOrEmpty(id) && waiting.Count < 2000) waiting[id] = new KeyValuePair<DateTime, string>(DateTime.UtcNow, What(thumbnailCreationData));
                    }
                }
            }
            catch { }
        }

        public static void DonePre(string renderId, object renderTarget)
        {
            try
            {
                lock (gate)
                {
                    KeyValuePair<DateTime, string> got;
                    string what = renderId ?? "?";
                    if (renderId != null && waiting.TryGetValue(renderId, out got)) { waiting.Remove(renderId); what = got.Value; }
                    done++;
                    if (renderTarget == null) { empty++; if (emptyWhat.Count < 8 && !emptyWhat.Contains(what)) emptyWhat.Add(what); }
                }
            }
            catch { }
        }

        // client tick (Battle.ClientTick via ScreenCheck.Tick): look every 10 s, tell at most every 5 min
        public static void Tick(Harmony h)
        {
            Retry(h);
            if (!patched || DateTime.UtcNow < nextLook) return;
            nextLook = DateTime.UtcNow.AddSeconds(10);
            string tell = null;
            lock (gate)
            {
                var old = waiting.Where(x => (DateTime.UtcNow - x.Value.Key).TotalSeconds > 15).ToList();
                bool bad = old.Count > 0 || refused > 0 || empty > 0;
                if (!bad || DateTime.UtcNow < nextTell) return;
                nextTell = DateTime.UtcNow.AddMinutes(5);
                int pend = -1; long gpu = -1;
                try { if (mPending != null) pend = Convert.ToInt32(mPending.Invoke(null, null)); } catch { }
                try { if (mGpu != null) gpu = Convert.ToInt64(mGpu.Invoke(null, null)); } catch { }
                tell = "pictures: asked " + asked + " (from cache " + fromCache + ", new renders " + newRenders + ", refused by every cache " + refused + ")"
                    + ", renders back " + done + " (EMPTY " + empty + ")"
                    + ", waiting over 15 s " + old.Count + (old.Count > 0 ? " (e.g. " + string.Join(", ", old.Take(5).Select(x => x.Value.Value).ToArray()) + ")" : "")
                    + "; engine pending " + pend + "; graphics " + (gpu >= 0 ? (gpu / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB" : "?")
                    + "; memory " + (System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576 / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " GB"
                    + (refusedWhat.Count > 0 ? "; refused: " + string.Join(", ", refusedWhat.ToArray()) : "")
                    + (emptyWhat.Count > 0 ? "; empty: " + string.Join(", ", emptyWhat.ToArray()) : "");
                foreach (var x in old) waiting.Remove(x.Key);   // told once
                refusedWhat.Clear(); emptyWhat.Clear();
            }
            if (tell != null) Guards.Tell("thumbs|" + DateTime.UtcNow.Ticks / TimeSpan.TicksPerMinute / 5, tell);
        }
    }
}
