// Tells how long the game controllers have been still. Windows doesn't count them as activity, so someone
// playing with one can look like they've left.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

public class PadMeter
{
    const int Nudge = 6000; // about a tenth of a stick's range, so a worn stick that drifts doesn't count
    public Func<Dictionary<string, int[]>> Read = ReadPads; // by controller: buttons, direction pad, then sticks and triggers from 0 to 65535
    Dictionary<string, int[]> before;
    DateTime last, moved;

    // Seconds since a button or stick last moved. Needs calling at least once a minute, and starts out assuming one just did.
    public double StillFor(DateTime now)
    {
        double gap = (now - last).TotalSeconds;
        bool fresh = before == null || gap > 60 || gap < 0;
        if (!fresh && gap < 0.9) return Since(now);
        if (fresh && Read == ReadPads) Rescan();
        Dictionary<string, int[]> pads = Read();
        if (fresh) moved = pads.Count > 0 ? now : DateTime.MinValue;
        else
            foreach (KeyValuePair<string, int[]> p in pads)
            {
                int[] old;
                if (!before.TryGetValue(p.Key, out old) || Moved(old, p.Value)) moved = now; // switching one on counts too
            }
        before = pads;
        last = now;
        return Since(now);
    }

    double Since(DateTime now) { return moved == DateTime.MinValue ? double.MaxValue : (now - moved).TotalSeconds; }

    // The older calls remember which controllers were connected, so have them look again.
    static void Rescan() { try { joyConfigChanged(0); } catch (EntryPointNotFoundException) { } }

    static bool Moved(int[] a, int[] b)
    {
        for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i] - b[i]) > (i < 2 ? 0 : Nudge)) return true;
        return false;
    }

    // XInput covers Xbox controllers and the ones Steam creates. The older joystick calls cover PlayStation and others.
    static Dictionary<string, int[]> ReadPads()
    {
        Dictionary<string, int[]> pads = new Dictionary<string, int[]>();
        try
        {
            for (uint i = 0; i < 4; i++)
            {
                XINPUT_STATE s;
                if (XInputGetState(i, out s) == 0)
                    pads["x" + i] = new[] { s.Buttons, 0, s.LeftTrigger * 257, s.RightTrigger * 257, s.LeftX + 32768, s.LeftY + 32768, s.RightX + 32768, s.RightY + 32768 };
            }
            for (uint i = 0, n = joyGetNumDevs(); i < n; i++)
            {
                JOYINFOEX j = new JOYINFOEX();
                j.Size = (uint)Marshal.SizeOf(typeof(JOYINFOEX));
                j.Flags = 0xFF;
                if (joyGetPosEx(i, ref j) == 0)
                    pads["j" + i] = new[] { unchecked((int)j.Buttons), (int)j.Pov, (int)j.X, (int)j.Y, (int)j.Z, (int)j.R, (int)j.U, (int)j.V };
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        return pads;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XINPUT_STATE { public uint Packet; public ushort Buttons; public byte LeftTrigger, RightTrigger; public short LeftX, LeftY, RightX, RightY; }
    [StructLayout(LayoutKind.Sequential)]
    struct JOYINFOEX { public uint Size, Flags, X, Y, Z, R, U, V, Buttons, Number, Pov, Reserved1, Reserved2; }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index, out XINPUT_STATE state);
    [DllImport("winmm.dll")] static extern uint joyConfigChanged(uint flags);
    [DllImport("winmm.dll")] static extern uint joyGetNumDevs();
    [DllImport("winmm.dll")] static extern uint joyGetPosEx(uint id, ref JOYINFOEX info);
}
