// Tests for V0.9.5: the explained disassembly (Explain.cs), the .asm for other
// assemblers (AsmWriter.cs), the web page (HtmlListing.cs), the Z80 emulator (Z80Cpu.cs)
// and making a control file by running a program (Zx81Trace.cs).
// Run by tests/run_tests.sh: V095Test.exe [zx81.rom]. The trace checks need the ROM.
// Prints one line per check and "all OK" (exit 0) or the number of failures (exit 1).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ZX81Compiler;

public static class V095Test
{
    static int fails = 0;

    static void Check(string what, bool ok, string detail = "")
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what + (!ok && detail.Length > 0 ? "  (" + detail + ")" : ""));
        if (!ok) fails++;
    }

    static string Ex(params int[] bytes)
    {
        var mem = new byte[0x10000];
        for (int i = 0; i < bytes.Length; i++) mem[0x4082 + i] = (byte)bytes[i];
        return Explain.Line(Z80Disasm.Decode(mem, 0x4082, a => Z80Disasm.KnownLabel(a)), mem);
    }

    /// <summary>A .p with one REM line holding the bytes at 16514 (BASIC only output).</summary>
    static PFile Program(byte[] code, string more = "")
    {
        string text = "1 REM " + string.Concat(code.Select(b => "\\" + b.ToString("X2"))) + "\n" + more + "10 RAND USR 16514\n";
        var r = Compiler.Compile(text, new Options { BasicOnly = true });
        return PFile.Load(r.PFile);
    }

    public static int Main(string[] args)
    {
        // V095Test.exe --screen rom file.p frames: run once in the trace machine and print
        // the screen (tests/tracecheck.py compares it with tests/run81.py)
        if (args.Length == 4 && args[0] == "--screen")
        {
            var sp = PFile.Load(File.ReadAllBytes(args[2]));
            var sr = Trace.Run(sp, File.ReadAllBytes(args[1]), new TraceOptions { Frames = int.Parse(args[3]), RandomKeys = false, OneRun = true });
            foreach (var row in Trace.Screen(Trace.Last).Take(22)) Console.WriteLine("|" + row + "|");
            Console.WriteLine("ended: " + string.Join(",", sr.Endings));
            return 0;
        }
        // ---- 1. every instruction can be explained, and the words are right
        int done = 0, failed = 0;
        var mem = new byte[0x10000];
        foreach (var pre in new[] { new int[0], new[] { 0xCB }, new[] { 0xED }, new[] { 0xDD }, new[] { 0xFD }, new[] { 0xDD, 0xCB, 5 }, new[] { 0xFD, 0xCB, 5 } })
            for (int op = 0; op < 256; op++)
            {
                Array.Clear(mem, 0x4000, 16);
                for (int i = 0; i < pre.Length; i++) mem[0x4000 + i] = (byte)pre[i];
                mem[0x4000 + pre.Length] = (byte)op;
                var ins = Z80Disasm.Decode(mem, 0x4000, a => null);
                if (ins.Invalid) continue;
                try { if (Explain.Line(ins, mem) == null) failed++; done++; }
                catch (Exception) { failed++; }
            }
        Check("every valid instruction is explained in words (" + done + " checked)", failed == 0, failed + " not");
        Check("LD HL,(D_FILE): HL = D_FILE", Ex(0x2A, 0x0C, 0x40) == "HL = D_FILE", Ex(0x2A, 0x0C, 0x40));
        Check("LD A,(HL): A = the byte at HL", Ex(0x7E) == "A = the byte at HL");
        Check("LD (DE),A: store A in the byte at DE", Ex(0x12) == "store A in the byte at DE");
        Check("DJNZ: a counted loop", Ex(0x10, 0xFE).Contains("a counted loop, like FOR ... NEXT"));
        Check("JR NZ: if not 0 (not equal)", Ex(0x20, 0x05).Contains("if not 0 (not equal)"));
        Check("RST 10h: print the character in A", Ex(0xD7).StartsWith("print the character in A"));
        Check("LD A,26h before RST 10h names the character", Ex(0x3E, 0x26, 0xD7) == "A = 38 (\"A\")", Ex(0x3E, 0x26, 0xD7));
        Check("RST 08h names the report", Ex(0xCF, 0x03) == "stop with error report 4 (the next byte is its code)", Ex(0xCF, 0x03));
        Check("CALL CLS: clear the screen", Ex(0xCD, 0x2A, 0x0A) == "call CLS: clear the screen (BASIC: CLS)", Ex(0xCD, 0x2A, 0x0A));
        Check("BIT 7,(IY+3Bh): CDFLAG by name", Ex(0xFD, 0xCB, 0x3B, 0x7E) == "test bit 7 of CDFLAG: Z if it is 0", Ex(0xFD, 0xCB, 0x3B, 0x7E));
        Check("IN A,(FEh): the keyboard", Ex(0xDB, 0xFE).Contains("keyboard"));
        Check("XOR A: A = 0", Ex(0xAF) == "A = 0 (and clear the carry)");
        Check("LDIR: copy BC bytes", Ex(0xED, 0xB0) == "copy BC bytes from HL to DE (forwards)");

        // ---- 2. routine summaries: a screen scroll, a fill, the keyboard, ROM calls
        var scroll = new byte[] { 0x2A, 0x0C, 0x40, 0x11, 0x72, 0x02, 0x19, 0xE5, 0x06, 0x21, 0x23, 0x10, 0xFD, 0xE5, 0xD1, 0xE1,
                                  0x0E, 0x13, 0x06, 0x21, 0x7E, 0x12, 0x1B, 0x2B, 0x10, 0xFA, 0x0D, 0x20, 0xF5, 0xC9 };
        var p = Program(scroll);
        var ca = CodeFinder.Analyze(p);
        var rs = Explain.Routines(p, ca, a => ca.Labels.Contains(a) ? "L" + a.ToString("X4") : Z80Disasm.KnownLabel(a));
        var r0 = rs.FirstOrDefault(r => r.Start == 0x4082);
        Check("the routine at 16514 is found, from RAND USR", r0 != null && r0.EntryNotes.Any(n => n.Contains("RAND USR")));
        Check("... it copies screen memory, with 3 loops, and returns", r0 != null && r0.Copies && r0.ScreenMemory && r0.Loops == 3 && r0.Returns,
              r0 == null ? "" : string.Join(" / ", r0.Summary()));
        Check("... its summary says it moves part of the picture", r0 != null && r0.Summary().Any(l => l.Contains("moves part of the picture")));
        var kb = Program(new byte[] { 0xCD, 0x2A, 0x0A, 0x3E, 0xFE, 0xDB, 0xFE, 0xCD, 0xBB, 0x02, 0xC9 });
        var cak = CodeFinder.Analyze(kb);
        var rk = Explain.Routines(kb, cak, a => Z80Disasm.KnownLabel(a)).First();
        Check("a routine that clears the screen and reads the keys: CLS, INKEY$", rk.Basic.Contains("CLS") && rk.Basic.Contains("INKEY$") && rk.RomCalls.Any(c => c.StartsWith("KEYBOARD")),
              string.Join(" / ", rk.Summary()));

        // ---- 3. the .asm: explained, for each assembler, and it still assembles to the same bytes
        string plain = CodeFinder.ToAsm(p, ca, "t.p");
        string expl = CodeFinder.ToAsm(p, ca, "t.p", null, new AsmOptions { Explain = true });
        Check("explained .asm has words and a routine summary", expl.Contains("HL = D_FILE") && expl.Contains("; Routine L4082") && expl.Contains("System variables used:"));
        Check("plain .asm has none", !plain.Contains("HL = D_FILE") && !plain.Contains("; Routine"));
        string why = "";
        bool same = false;
        try
        {
            var za = new Z80Asm();
            foreach (var l in expl.Replace("\r", "").Split('\n')) if (!l.Trim().StartsWith("ORG")) za.Line(l);
            byte[] b = za.Assemble(0x4082, false);
            same = b.Length >= scroll.Length && b.Take(scroll.Length).SequenceEqual(scroll);
        }
        catch (Exception e) { why = e.Message; }
        Check("the explained .asm assembles back to the same bytes (the Toolkit's assembler)", same, why);
        string sj = CodeFinder.ToAsm(p, ca, "game.p", null, new AsmOptions { Syntax = AsmSyntax.Sjasmplus });
        string zd = CodeFinder.ToAsm(p, ca, "game.p", null, new AsmOptions { Syntax = AsmSyntax.Z88dk });
        Check("sjasmplus: OUTPUT before each block", sj.Contains("OUTPUT \"game_4082.bin\"") && sj.Contains("sjasmplus game.asm"));
        Check("z88dk: a SECTION for each block", zd.Contains("SECTION code_4082") && zd.Contains("z88dk-z80asm -b"));
        Check("--syntax names", AsmOptions.ParseSyntax("pasmo") == AsmSyntax.Pasmo && AsmOptions.ParseSyntax("SJASMPLUS") == AsmSyntax.Sjasmplus &&
              AsmOptions.ParseSyntax("z80asm") == AsmSyntax.Z88dk && AsmOptions.ParseSyntax("tasm") == null);

        // ---- 4. the web page
        var gfx = scroll.Concat(new byte[] { 0x18, 0x3C, 0x7E, 0xFF, 0xFF, 0x7E, 0x3C, 0x18, 0x26, 0x27, 0x28, 0x80, 0x81, 0x00, 0x00, 0x00 }).ToArray();
        var pg = Program(gfx);
        var cag = CodeFinder.Analyze(pg);
        string html = HtmlListing.Build(pg, cag, "t.p", null);
        int opens = html.Split(new[] { "<table" }, StringSplitOptions.None).Length - 1, closes = html.Split(new[] { "</table>" }, StringSplitOptions.None).Length - 1;
        Check("web page: one document, tables closed", html.StartsWith("<!DOCTYPE html>") && html.TrimEnd().EndsWith("</html>") && opens == closes, opens + " / " + closes);
        Check("... jumps are links to their labels", html.Contains("id=\"a408C\"") && html.Contains("href=\"#a408C\""));
        Check("... ROM names and system variables explained on hover", html.Contains("class=\"sv\" title=\"start of the display file"));
        Check("... the data is drawn (characters and tiles)", html.Contains("<svg") && html.Contains("Pictures of the data"));
        Check("... nothing from other sites", !html.Contains("http://") || html.Split(new[] { "http://" }, StringSplitOptions.None).Length - 1 == html.Split(new[] { "http://www.w3.org/2000/svg" }, StringSplitOptions.None).Length - 1);

        // ---- 5. the Z80: results a real Z80 gives
        Func<byte[], Z80Cpu> run = code =>
        {
            var c = new Z80Cpu();
            Array.Copy(code, 0, c.Mem, 0x8000, code.Length);
            c.PC = 0x8000; c.SP = 0xFF00;
            for (int i = 0; i < 1000 && c.Mem[c.PC] != 0x76; i++) c.Step();
            return c;
        };
        var z = run(new byte[] { 0x3E, 0x15, 0xC6, 0x27, 0x27, 0x76 });          // LD A,15h ; ADD A,27h ; DAA
        Check("DAA after 15 + 27 gives 42 (decimal)", z.A == 0x42, z.A.ToString("X2"));
        z = run(new byte[] { 0x3E, 0x7F, 0xC6, 0x01, 0x76 });                      // 7Fh + 1: overflow, sign, half carry
        Check("ADD 7Fh + 1: S, H and P/V set, carry clear", z.A == 0x80 && (z.F & 0x80) != 0 && (z.F & 0x10) != 0 && (z.F & 0x04) != 0 && (z.F & 0x01) == 0, z.F.ToString("X2"));
        z = run(new byte[] { 0x3E, 0x01, 0xED, 0x44, 0x76 });                      // NEG
        Check("NEG of 1 is FFh with carry", z.A == 0xFF && (z.F & 0x01) != 0);
        z = run(new byte[] { 0x21, 0x00, 0x10, 0x11, 0x01, 0x00, 0x37, 0xED, 0x52, 0x76 });   // SBC HL,DE with carry
        Check("SBC HL,DE: 1000h - 1 - carry = 0FFEh", z.HL == 0x0FFE, z.HL.ToString("X4"));
        z = run(new byte[] { 0x21, 0x00, 0x90, 0x11, 0x00, 0xA0, 0x01, 0x03, 0x00, 0x36, 0x55, 0xED, 0xB0, 0x76 });
        Check("LDIR copies and leaves BC = 0", z.Mem[0xA000] == 0x55 && z.BC == 0 && z.HL == 0x9003 && z.DE == 0xA003);
        z = run(new byte[] { 0xDD, 0x21, 0x00, 0x90, 0xDD, 0x36, 0x05, 0x81, 0xDD, 0xCB, 0x05, 0x06, 0xDD, 0x7E, 0x05, 0x76 });
        Check("(IX+5): LD n, RLC, read back", z.A == 0x03 && z.Mem[0x9005] == 0x03, z.A.ToString("X2"));
        z = run(new byte[] { 0xDD, 0x21, 0x34, 0x12, 0xDD, 0x7C, 0x76 });          // LD A,IXH (undocumented)
        Check("undocumented LD A,IXH", z.A == 0x12);
        z = run(new byte[] { 0x06, 0x05, 0x3E, 0x00, 0x3C, 0x10, 0xFD, 0x76 });    // a DJNZ loop
        Check("DJNZ loop runs 5 times", z.A == 5 && z.B == 0);
        z = run(new byte[] { 0x31, 0x00, 0xFF, 0xCD, 0x08, 0x80, 0x76, 0x76, 0x3E, 0x07, 0xC9 });
        Check("CALL and RET", z.A == 7 && z.SP == 0xFF00 && z.PC == 0x8006);

        // ---- 6. making a control file by running a program (needs the ZX81 ROM)
        string romFile = args.Length > 0 ? args[0] : "tests/zx81.rom";
        if (!File.Exists(romFile)) Console.WriteLine("(skipped: running programs needs the ZX81 ROM at " + romFile + ")");
        else
        {
            var rom = File.ReadAllBytes(romFile);
            // m1: machine code kept in line 1, called with USR from compiled BASIC
            var cm = Compiler.Compile(File.ReadAllText("tests/m1.bas"), new Options { MakeListing = false });
            var pm = PFile.Load(cm.PFile);
            var tr = Trace.Run(pm, rom, new TraceOptions { Frames = 400, RandomKeys = false, OneRun = true });
            Check("m1 runs to its end", tr.Endings.Count == 1 && tr.Endings[0] == "the end of the program", string.Join(",", tr.Endings));
            var screen = Trace.Screen(Trace.Last);
            Check("... and prints what ZX81 BASIC prints (33364 from USR 16514)", screen.Any(r => r.Contains("33364")), screen.FirstOrDefault(r => r.Trim().Length > 0) ?? "");
            var made = tr.ToControlFile(pm, null);
            Check("... the control file has CODE for line 1's routines and the compiled code", made.Code.Any(c => c[0] == 0x4082) && made.Code.Any(c => c[0] == cm.CodeStart),
                  string.Join(" ", made.Code.Select(c => c[0].ToString("X4") + "-" + c[1].ToString("X4"))));
            Check("... and DATA for the bytes PEEKed in line 1", made.Data.Any(d => d[0] <= 16533 && d[1] > 16533) || made.Code.Any(c => c[0] <= 16533 && c[1] > 16533));
            var reread = ControlFile.Parse(tr.Header("m1.p", new TraceOptions()) + made.Save("m1.p"));
            Check("... it reads back as a control file", reread.Problems.Count == 0 && reread.Code.Count == made.Code.Count);
            // a BASIC program with PAUSE and INKEY$: the ROM's display loop is used, random keys go in
            var pb = PFile.Load(Compiler.Compile("10 PRINT \"WAIT\"\n20 PAUSE 50\n30 IF INKEY$=\"\" THEN GOTO 30\n40 PRINT \"KEY\"\n", new Options { BasicOnly = true }).PFile);
            var tb = Trace.Run(pb, rom, new TraceOptions { Frames = 600, OneRun = true });
            Check("BASIC with PAUSE and INKEY$ gets past them with random keys", Trace.Screen(Trace.Last).Any(r => r.StartsWith("KEY")), string.Join(",", tb.Endings));
            // control file labels are kept
            var old = new ControlFile(); old.Labels[0x4082] = "scroll"; old.Comments[0x4082] = new List<string> { "moves the screen" };
            var kept = tr.ToControlFile(pm, old);
            Check("labels and comments of the old control file are kept", kept.Labels[0x4082] == "scroll" && kept.Comments[0x4082][0] == "moves the screen");
        }

        Console.WriteLine(fails == 0 ? "all OK" : fails + " failure(s)");
        return fails == 0 ? 0 : 1;
    }
}
