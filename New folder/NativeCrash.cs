// ============================================================================================================
//  NativeCrash.cs (v1, 15/12/2026) — players' games: what the engine was doing when it crashed inside itself.
//
//  15/12: three crashes (ويز 22:51, Ioren 23:33, عبدالغني 22:09 — all field battles) were the same: an access
//  violation reading 0x20 at TaleWorlds.Native.dll+0x32AAD7 (a native function got a null object as its first
//  argument). Nothing in .NET sees it, the full dumps (1.5 GB) stay on the players' PCs, and the only hint was
//  Coop's log full of "Mounted puppet death" lines just before. We want the cause without asking players for files.
//
//  What this does, on players' games only:
//   1. Flight recorder: the last 120 battle events that touch the engine's agents — every agent removed (killed,
//      knocked out, fled, deleted) with: human/horse, its index, its rider/horse and theirs, active, the state it
//      went to, who controls it (this PC's AI / player / a puppet run by another PC), and a battle line every 5 s
//      (agents, horses, riderless horses, active per side). Kept in memory, written to
//      %LocalAppData%\Aurelion\flight.txt every 2 s (the file of the session before goes to flight.txt.prev).
//   2. Engine crash catcher: a Windows "vectored exception handler" that only LOOKS: when an access violation
//      happens INSIDE TaleWorlds.Native.dll it writes, before the game dies, native-crash.txt with the crash place
//      (module+offset), the registers, the native call chain read from the stack (module+offset of every return
//      address), the managed thread and the flight recorder. It never handles the error (the game goes on exactly as
//      before: it crashes as it would have), at most 3 times a session.
//   Both files go to the server with the next crash report (CrashReport.cs), like the black box.
// ============================================================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Aurelion.Core
{
    public static class NativeCrash
    {
        public const string Version = "1";
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;
        static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Aurelion"); } }
        public static string FlightFile { get { return Path.Combine(Dir, "flight.txt"); } }
        public static string CrashFile { get { return Path.Combine(Dir, "native-crash.txt"); } }

        // ---------------------------------------------------------------- 1. flight recorder
        static readonly string[] ring = new string[120];
        static int next, count; static bool dirty;
        static readonly object gate = new object();
        static Timer timer;
        public static void Rec(string line)
        {
            var t = DateTime.Now.ToString("HH:mm:ss.fff", IC) + "  " + line;
            lock (gate) { ring[next] = t; next = (next + 1) % ring.Length; if (count < ring.Length) count++; dirty = true; }
        }
        static string RingText()
        {
            var sb = new StringBuilder();
            lock (gate) { int s = (next - count + ring.Length) % ring.Length; for (int i = 0; i < count; i++) sb.Append(ring[(s + i) % ring.Length]).Append("\r\n"); }
            return sb.ToString();
        }
        static void Flush(bool force)
        {
            try { lock (gate) { if (!dirty && !force) return; dirty = false; } File.WriteAllText(FlightFile, RingText(), Encoding.UTF8); } catch { }
        }

        static object G(object o, string p) { try { var pi = o == null ? null : o.GetType().GetProperty(p); return pi == null ? null : pi.GetValue(o, null); } catch { return null; } }
        static object A(object o) { try { var mi = o == null ? null : o.GetType().GetMethod("IsActive", Type.EmptyTypes); return mi == null ? null : mi.Invoke(o, null); } catch { return null; } }
        static string I(object agent) { var v = G(agent, "Index"); return v == null ? "-" : Convert.ToString(v, IC); }
        public static void AgentRemoved(object agent, object[] args)
        {
            try
            {
                if (agent == null) return;
                bool human = G(agent, "IsHuman") is bool && (bool)G(agent, "IsHuman");
                bool mount = G(agent, "IsMount") is bool && (bool)G(agent, "IsMount");
                var rider = mount ? G(agent, "RiderAgent") : null;
                var horse = human ? G(agent, "MountAgent") : null;
                var ctl = G(agent, "Controller");
                string state = args != null && args.Length > 2 && args[2] != null ? Convert.ToString(args[2], IC) : "?";
                Rec("removed " + (human ? "man" : mount ? "horse" : "other") + " #" + I(agent) + " state " + state + " ctl " + Convert.ToString(ctl, IC)
                    + " active " + Convert.ToString(A(agent), IC)
                    + (horse != null ? " | his horse #" + I(horse) + " active " + Convert.ToString(A(horse), IC) + " rider " + I(G(horse, "RiderAgent")) : "")
                    + (rider != null ? " | its rider #" + I(rider) + " active " + Convert.ToString(A(rider), IC) + " his horse " + I(G(rider, "MountAgent")) : (mount ? " | no rider" : "")));
            }
            catch { }
        }
        static DateTime nextLine = DateTime.MinValue;
        public static void Tick(object mission)
        {
            if (!on || mission == null) return;
            var now = DateTime.UtcNow; if (now < nextLine) return; nextLine = now.AddSeconds(5);
            try
            {
                var agents = G(mission, "Agents") as System.Collections.IEnumerable;
                int n = 0, horses = 0, loose = 0, act = 0;
                if (agents != null) foreach (var a in agents)
                {
                    n++;
                    { var av = A(a); if (av is bool && (bool)av) act++; }
                    if (G(a, "IsMount") is bool && (bool)G(a, "IsMount")) { horses++; if (G(a, "RiderAgent") == null) loose++; }
                }
                Rec("battle " + Convert.ToString(G(mission, "SceneName"), IC) + ": agents " + n + " (active " + act + "), horses " + horses + " (no rider " + loose + ")");
            }
            catch { }
        }

        // ---------------------------------------------------------------- 2. engine crash catcher
        [UnmanagedFunctionPointer(CallingConvention.Winapi)] delegate int Veh(IntPtr pointers);
        [DllImport("kernel32.dll")] static extern IntPtr AddVectoredExceptionHandler(uint first, Veh handler);
        [StructLayout(LayoutKind.Sequential)] struct MBI { public IntPtr BaseAddress, AllocationBase; public uint AllocationProtect; public IntPtr RegionSize; public uint State, Protect, Type; }
        [DllImport("kernel32.dll")] static extern IntPtr VirtualQuery(IntPtr address, out MBI info, IntPtr length);

        sealed class Mod { public string Name; public long Base, End; }
        static Mod[] mods = new Mod[0];
        static long nativeBase, nativeEnd;
        static Veh keep; static int caught; static bool on;

        public static void Install()
        {
            if (on) return;
            try
            {
                Directory.CreateDirectory(Dir);
                try { if (File.Exists(FlightFile)) { var p = FlightFile + ".prev"; if (File.Exists(p)) File.Delete(p); File.Move(FlightFile, p); } } catch { }
                LoadModules();
                if (nativeBase == 0) { Log.W("NativeCrash: TaleWorlds.Native.dll not found, crash catcher OFF (flight recorder on)"); }
                else { keep = Handler; AddVectoredExceptionHandler(1, keep); }
                timer = new Timer(_ => Flush(false), null, 2000, 2000);
                on = true;
                Log.W("NativeCrash v" + Version + ": flight recorder on" + (nativeBase != 0 ? ", engine crash catcher on (only looks)" : ""));
            }
            catch (Exception e) { Log.W("NativeCrash: " + e.Message); }
        }
        static void LoadModules()
        {
            var l = new List<Mod>();
            foreach (ProcessModule m in Process.GetCurrentProcess().Modules)
            {
                try
                {
                    var md = new Mod { Name = m.ModuleName, Base = m.BaseAddress.ToInt64(), End = m.BaseAddress.ToInt64() + m.ModuleMemorySize };
                    l.Add(md);
                    if (string.Equals(m.ModuleName, "TaleWorlds.Native.dll", StringComparison.OrdinalIgnoreCase)) { nativeBase = md.Base; nativeEnd = md.End; }
                }
                catch { }
            }
            mods = l.ToArray();
        }
        static string Where(long a)
        {
            foreach (var m in mods) if (a >= m.Base && a < m.End) return m.Name + "+0x" + (a - m.Base).ToString("X", IC);
            return null;
        }

        static int Handler(IntPtr ptrs)
        {
            try
            {
                if (caught >= 3 || ptrs == IntPtr.Zero) return 0;
                var rec = Marshal.ReadIntPtr(ptrs, 0); var ctx = Marshal.ReadIntPtr(ptrs, 8);
                if (rec == IntPtr.Zero || ctx == IntPtr.Zero) return 0;
                uint code = (uint)Marshal.ReadInt32(rec, 0);
                if (code != 0xC0000005) return 0;
                long addr = Marshal.ReadInt64(rec, 16);
                if (addr < nativeBase || addr >= nativeEnd) return 0;      // only crashes inside the engine
                caught++;
                var sb = new StringBuilder();
                sb.Append("Engine crash caught at ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", IC)).Append(" (thread ").Append(Thread.CurrentThread.ManagedThreadId).Append(")\r\n");
                int np = Marshal.ReadInt32(rec, 24);
                long rw = np > 0 ? Marshal.ReadInt64(rec, 32) : -1, at = np > 1 ? Marshal.ReadInt64(rec, 40) : -1;
                sb.Append("access violation ").Append(rw == 0 ? "reading" : rw == 1 ? "writing" : rw == 8 ? "executing" : "?").Append(" 0x").Append(at.ToString("X", IC))
                  .Append(" at ").Append(Where(addr) ?? ("0x" + addr.ToString("X", IC))).Append("\r\n");
                string[] rn = { "rax", "rcx", "rdx", "rbx", "rsp", "rbp", "rsi", "rdi", "r8", "r9", "r10", "r11", "r12", "r13", "r14", "r15" };
                for (int i = 0; i < rn.Length; i++)
                {
                    long v = Marshal.ReadInt64(ctx, 0x78 + i * 8);
                    sb.Append(rn[i]).Append("=0x").Append(v.ToString("X", IC)); var w = Where(v); if (w != null) sb.Append(" (").Append(w).Append(")");
                    sb.Append(i % 4 == 3 ? "\r\n" : "  ");
                }
                // the native call chain: return addresses on the stack, read only inside the stack's own memory region
                long rsp = Marshal.ReadInt64(ctx, 0x98);
                MBI mbi; long end = rsp + 16 * 1024;
                if (VirtualQuery(new IntPtr(rsp), out mbi, new IntPtr(Marshal.SizeOf(typeof(MBI)))) != IntPtr.Zero)
                    end = Math.Min(end, mbi.BaseAddress.ToInt64() + mbi.RegionSize.ToInt64());
                sb.Append("call chain (stack):\r\n");
                int shown = 0;
                for (long p = rsp; p + 8 <= end && shown < 60; p += 8)
                {
                    long v = Marshal.ReadInt64(new IntPtr(p));
                    var w = Where(v);
                    if (w != null) { sb.Append("  ").Append(w).Append("\r\n"); shown++; }
                }
                sb.Append("\r\nmanaged: ").Append(Environment.StackTrace.Replace("\r\n", " <- ")).Append("\r\n");
                sb.Append("\r\nlast battle events (flight recorder):\r\n").Append(RingText());
                File.WriteAllText(CrashFile, sb.ToString(), Encoding.UTF8);
                Flush(true);
            }
            catch { }
            return 0;   // EXCEPTION_CONTINUE_SEARCH: we only looked
        }
    }
}
