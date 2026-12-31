// =====================================================================================
//  Zx81Trace.cs - run a ZX81 program on the Z80 emulator and write a control file of
//  the bytes it ran as code and used as data (V0.9.5; zx81dc --make-ctl)
// -------------------------------------------------------------------------------------
//  The program runs in the ZX81's own ROM, which the user supplies (it is copyright and
//  isn't part of the Toolkit). The machine is a ZX81 with 16K or more RAM, but without
//  the TV picture, the same way the test harness (tests/run81.py) runs programs:
//    * FAST, SLOW and SLOW_FAST return at once and SET-FAST doesn't HALT, so everything
//      runs as in FAST mode; FRAMES counts down once a frame (about 16,000 T-states)
//    * the ROM's display loop (0229h) runs, so PAUSE and waiting for a key work, but
//      where it would draw the picture (0277h) the frame ends instead
//    * HALT ends the frame; the keyboard is read from the ports as on a ZX81 (IN from
//      port FEh), with keys pressed at random (or from a script) so menus are passed
//    * writes to the ROM are ignored; the printer, SAVE and COPY do nothing
//    * an error report (0058h), the end of the program, LOAD and NEW end a run; the
//      program is started again (fresh from the file) until the time is used up
//  The program starts as on a ZX81 after LOAD: at its auto-run line, or line 1.
//
//  Every byte the Z80 fetches as an instruction in RAM is code; every byte the machine
//  code in RAM reads or writes (and never runs) is data. Trace.ToControlFile turns that
//  into CODE start end and DATA start length lines for the program's BASIC lines, kept
//  with any LABEL and COMMENT lines of a control file already there.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ZX81Compiler
{
    public class TraceOptions
    {
        public int Frames = 3000;            // how long to run: 50 frames = 1 second
        public bool RandomKeys = true;       // press keys at random
        public int Seed = 1;
        /// <summary>Keys to press: (frame, key) as in run81.py; key = a ZX81 character, "NL", "SPACE".</summary>
        public List<KeyValuePair<int, string>> Keys = new List<KeyValuePair<int, string>>();
        public int RamTop = 0x8000;
        /// <summary>Stop when the program ends instead of starting it again (for tests).</summary>
        public bool OneRun;
    }

    public class TraceResult
    {
        public readonly bool[] Code = new bool[0x10000];      // fetched as an instruction (or its operand)
        public readonly bool[] Data = new bool[0x10000];      // read or written by machine code in RAM
        public readonly bool[] Entry = new bool[0x10000];     // the first byte of an instruction
        public int Runs, Frames;
        public readonly List<string> Endings = new List<string>();   // how each run ended
        public readonly List<string> Notes = new List<string>();
        public long Instructions;
        public int CodeOutside;              // code bytes run outside the program's lines

        /// <summary>A control file: CODE ranges for each run of bytes executed in the BASIC
        /// lines, DATA for bytes the code used but never ran. Labels and comments of old
        /// (a control file already there) are kept.</summary>
        public ControlFile ToControlFile(PFile p, ControlFile old)
        {
            var c = new ControlFile();
            int lo = 0x407D, hi = p.DFile;
            for (int a = lo; a < hi; )
            {
                if (!Code[a]) { a++; continue; }
                int s = a;
                while (a < hi)
                {
                    while (a < hi && Code[a]) a++;
                    // a gap of up to 3 bytes that weren't used as data (a branch not taken,
                    // say) is decoded with the rest: one range instead of many
                    int g = a;
                    while (g < hi && g < a + 4 && !Code[g] && !Data[g]) g++;
                    if (g < hi && g - a <= 3 && Code[g]) a = g; else break;
                }
                c.Code.Add(new[] { s, a });
            }
            for (int a = lo; a < hi; )
            {
                if (!Data[a] || Code[a]) { a++; continue; }
                int s = a;
                while (a < hi && Data[a] && !Code[a]) a++;
                // only data inside lines that hold code (REM lines with machine code)
                c.Data.Add(new[] { s, a });
            }
            if (old != null)
            {
                foreach (var kv in old.Labels) c.Labels[kv.Key] = kv.Value;
                foreach (var kv in old.Comments) c.Comments[kv.Key] = new List<string>(kv.Value);
            }
            return c;
        }

        /// <summary>The header for the control file: how it was made.</summary>
        public string Header(string name, TraceOptions o)
        {
            var sb = new StringBuilder();
            sb.AppendLine("; Made by running " + name + " in the ZX81 ROM for " + Frames + " frames (" + (Frames / 50) + " seconds)" +
                          (o.RandomKeys ? ", pressing keys at random" : "") + ": zx81dc --make-ctl.");
            sb.AppendLine("; CODE: bytes run as instructions. DATA: bytes the machine code read or wrote but never ran.");
            sb.AppendLine("; Bytes not listed weren't reached: run it for longer, or with other keys, to find more.");
            sb.AppendLine("; " + Runs + " run" + (Runs == 1 ? "" : "s") + " (" + string.Join("; ", Endings.Distinct().Take(6)) + "), " + Instructions.ToString("N0") + " instructions.");
            foreach (var n in Notes) sb.AppendLine("; " + n);
            return sb.ToString();
        }
    }

    /// <summary>A ZX81 without its TV picture, for tracing.</summary>
    public class Zx81Machine : Z80Cpu
    {
        public TraceResult Result;
        readonly bool[] keys = new bool[40];     // the 40 keys: half-row * 5 + bit
        public bool Tracing;

        public override int Read(int a)
        {
            a &= 0xFFFF;
            TStates += 3;
            if (Tracing && InstrPC >= 0x4000 && a >= 0x4000) Result.Data[a] = true;
            return Mem[a];
        }

        public override void Write(int a, int v)
        {
            a &= 0xFFFF;
            TStates += 3;
            if (a < 0x4000) return;                                   // the ROM can't be written
            if (Tracing && InstrPC >= 0x4000) Result.Data[a] = true;
            Mem[a] = (byte)v;
        }

        public override int Fetch(bool m1)
        {
            if (Tracing && PC >= 0x4000) { Result.Code[PC] = true; if (PC == InstrPC) Result.Entry[PC] = true; }
            return base.Fetch(m1);
        }

        public override int In(int port)
        {
            if ((port & 1) == 0)
            {
                // keyboard: each 0 bit of the high byte selects a half-row; a key down reads as 0
                int hiByte = (port >> 8) & 0xFF, v = 0x1F;
                for (int row = 0; row < 8; row++)
                    if ((hiByte & (1 << row)) == 0)
                        for (int bit = 0; bit < 5; bit++)
                            if (keys[row * 5 + bit]) v &= ~(1 << bit);
                return v | 0xE0;                     // bits 5-7: not keys
            }
            return 0xFF;
        }

        /// <summary>The keyboard matrix: for each half-row (port bits 8-15), the keys from bit 0.</summary>
        static readonly string[][] Matrix = {
            new[] { "SHIFT", "Z", "X", "C", "V" }, new[] { "A", "S", "D", "F", "G" }, new[] { "Q", "W", "E", "R", "T" },
            new[] { "1", "2", "3", "4", "5" }, new[] { "0", "9", "8", "7", "6" }, new[] { "P", "O", "I", "U", "Y" },
            new[] { "NL", "L", "K", "J", "H" }, new[] { "SPACE", ".", "M", "N", "B" } };

        public void SetKeys(string key)
        {
            Array.Clear(keys, 0, keys.Length);
            if (key == null) return;
            for (int r = 0; r < 8; r++)
                for (int b = 0; b < 5; b++)
                    if (Matrix[r][b] == key) keys[r * 5 + b] = true;
        }

        public bool AnyKey { get { return keys.Any(k => k); } }
    }

    public static class Trace
    {
        /// <summary>Run the program and record its code and data. rom: the 8K ZX81 ROM.</summary>
        public static TraceResult Run(PFile p, byte[] rom, TraceOptions o)
        {
            if (rom == null || rom.Length < 0x2000) throw new ArgumentException("the ZX81 ROM must be 8K (8192 bytes)");
            var res = new TraceResult();
            var rnd = new Random(o.Seed);
            var script = new Dictionary<int, string>();
            foreach (var kv in o.Keys) for (int k = kv.Key; k < kv.Key + 5; k++) script[k] = kv.Value;
            string[] pool = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P",
                              "A", "S", "D", "F", "G", "H", "J", "K", "L", "Z", "X", "C", "V", "B", "N", "M", "NL", "NL", "5", "6", "7", "8" };
            string held = null; int holdLeft = 0, gapLeft = 20;
            int frame = 0;
            var m = new Zx81Machine { Result = res };
            Last = m;
            while (frame < o.Frames)
            {
                // a fresh start, as after LOAD
                Start(m, p, rom, o);
                res.Runs++;
                string ended = null;
                while (frame < o.Frames && ended == null)
                {
                    // the keys for this frame
                    string key;
                    if (script.TryGetValue(frame, out key)) { }
                    else if (o.RandomKeys)
                    {
                        if (holdLeft > 0) { holdLeft--; key = held; }
                        else if (gapLeft > 0) { gapLeft--; key = null; }
                        else { held = pool[rnd.Next(pool.Length)]; holdLeft = 2 + rnd.Next(6); gapLeft = 3 + rnd.Next(12); key = held; }
                    }
                    else key = null;
                    m.SetKeys(key);
                    long end = m.TStates + 16000;
                    bool displayed = false;
                    while (m.TStates < end && ended == null)
                    {
                        int pc = m.PC;
                        if (pc < 0x4000 && Trap(m, pc, ref ended, ref displayed)) { if (displayed) break; continue; }
                        m.Tracing = true;
                        m.Step();
                        res.Instructions++;
                        if (m.Halted) { m.Halted = false; break; }
                        if (res.Instructions > 2000000000L) ended = "too long";
                    }
                    if (!displayed)
                    {
                        int fr = (m.Mem[0x4034] | m.Mem[0x4035] << 8) - 1;      // FRAMES counts down once a frame
                        m.Mem[0x4034] = (byte)fr; m.Mem[0x4035] = (byte)((fr >> 8) & 0xFF);
                    }
                    frame++;
                }
                if (ended != null) res.Endings.Add(ended);
                if (ended == "LOAD" || ended == "NEW" || o.OneRun) break;     // nothing more to see
            }
            res.Frames = frame;
            int outside = 0;
            for (int a = 0x4000; a < 0x10000; a++) if (res.Code[a] && (a < 0x407D || a >= p.DFile)) outside++;
            res.CodeOutside = outside;
            if (outside > 0)
                res.Notes.Add(outside + " bytes were run outside the program's lines (machine code copied elsewhere, e.g. above RAMTOP, or kept in a variable): they aren't in the file, so they aren't listed.");
            return res;
        }

        static void Start(Zx81Machine m, PFile p, byte[] rom, TraceOptions o)
        {
            Array.Clear(m.Mem, 0, m.Mem.Length);
            Array.Copy(rom, 0, m.Mem, 0, 0x2000);
            Array.Copy(rom, 0, m.Mem, 0x2000, 0x2000);               // the ROM again at 2000h, as on a ZX81
            m.Mem[0x0F23] = 0xC9; m.Mem[0x0F2B] = 0xC9;              // FAST, SLOW: return
            m.Mem[0x0207] = 0xC9;                                    // SLOW_FAST: return
            m.Mem[0x02EC] = 0x00;                                    // SET-FAST: no HALT
            Array.Copy(p.Mem, PFile.Base, m.Mem, PFile.Base, Math.Min(p.FileEnd, 0x10000) - PFile.Base);
            m.Mem[0x4004] = (byte)o.RamTop; m.Mem[0x4005] = (byte)(o.RamTop >> 8);
            m.Mem[0x4000] = 0xFF;                                    // ERR_NR: no error
            m.Mem[0x4001] = 0x80;                                    // FLAGS
            m.Mem[0x403B] &= 0x7F;                                   // CDFLAG: FAST (no picture)
            m.IY = 0x4000; m.I = 0x1E; m.IM = 1;
            m.SP = o.RamTop - 4;
            m.Mem[0x4002] = (byte)m.SP; m.Mem[0x4003] = (byte)(m.SP >> 8);   // ERR_SP
            // start the BASIC at its auto-run line (NXTLIN), or the first line, in the ROM's
            // interpreter: at 066Ch HL = the line after, DE = this line's text
            int first = 0x407D;
            int nxt = m.Mem[0x4029] | m.Mem[0x402A] << 8;
            if (p.AutoRunLine != null && nxt >= 0x407D && nxt < p.DFile) first = nxt;
            int len = m.Mem[first + 2] | m.Mem[first + 3] << 8;
            m.Mem[0x4007] = m.Mem[first + 1]; m.Mem[0x4008] = m.Mem[first];   // PPC
            m.DE = first + 4;
            m.HL = first + 4 + len;
            m.PC = 0x066C;
            m.Halted = false;
        }

        /// <summary>ROM addresses that are caught instead of run. True if the PC was changed.</summary>
        static bool Trap(Zx81Machine m, int pc, ref string ended, ref bool displayed)
        {
            switch (pc)
            {
                case 0x0058:                                   // ERROR-3: a report (L = its code - 1)
                {
                    const string reports = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
                    int code = m.L + 1;
                    ended = "report " + (code >= 0 && code < reports.Length ? reports[code].ToString() : "?");
                    return true;
                }
                case 0x06AE: ended = "the end of the program"; return true;
                case 0x0343: ended = "LOAD"; return true;
                case 0x03C3: ended = "NEW"; return true;
                case 0x02FB: Ret(m); return true;              // SAVE: as if saved
                case 0x0869: Ret(m); return true;              // COPY: no printer
                case 0x0871:                                   // COPY-BUFF: a printer line, then empty the buffer
                    for (int i = 0; i < 32; i++) m.Mem[0x403C + i] = 0;
                    m.Mem[0x405C] = 0x76; m.Mem[0x4038] = 0xBC;
                    Ret(m); return true;
                case 0x0277:                                   // the display loop would draw the picture: end the frame
                    m.PC = 0x0229; displayed = true; return true;
            }
            return false;
        }

        /// <summary>The screen as text after a run (for tests): 24 rows of 32, from D_FILE.</summary>
        public static List<string> Screen(Zx81Machine m)
        {
            var rows = new List<string>();
            int a = (m.Mem[0x400C] | m.Mem[0x400D] << 8) + 1;
            for (int r = 0; r < 24 && a < 0x10000; r++)
            {
                var sb = new StringBuilder();
                while (a < 0x10000 && m.Mem[a] != 0x76 && sb.Length < 40)
                {
                    int c = m.Mem[a++];
                    sb.Append((c & 0x7F) < 0x40 ? Charset.Printable[c & 0x3F] : '?');
                }
                a++;
                rows.Add(sb.ToString().PadRight(32).Substring(0, 32));
            }
            return rows;
        }

        /// <summary>The machine of the last Run (for tests).</summary>
        [ThreadStatic] public static Zx81Machine Last;

        static void Ret(Zx81Machine m) { m.PC = m.Mem[m.SP] | m.Mem[(m.SP + 1) & 0xFFFF] << 8; m.SP = (m.SP + 2) & 0xFFFF; }
    }
}
