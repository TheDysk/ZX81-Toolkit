// Tests for V0.9.3: machine code kept in REM lines (KeptLines.cs), lines written as \hh
// byte codes, long strings, and compiling the way older versions did for the decompiler.
// Run by tests/run_tests.sh. Prints one line per check and "all OK" (exit 0) or the
// number of failures (exit 1).
using System;
using System.Collections.Generic;
using System.Linq;
using ZX81Compiler;

public static class KeepTest
{
    static int fails = 0;

    static void Check(string what, bool ok, string detail = "")
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what + (!ok && detail.Length > 0 ? "  (" + detail + ")" : ""));
        if (!ok) fails++;
    }

    static CompileResult C(string text, Options o = null) { return Compiler.Compile(text, o ?? new Options { MakeListing = false }); }
    static string Msgs(CompileResult r) { return string.Join(" / ", r.Diagnostics.Select(d => d.ToString())); }
    static int Word(byte[] p, int addr) { return p[addr - 0x4009] | p[addr - 0x4009 + 1] << 8; }
    static int LineNo(byte[] p, int addr) { return p[addr - 0x4009] << 8 | p[addr - 0x4009 + 1]; }

    // a little machine code: LD HL,(D_FILE) / INC HL / LD A,8 / LD (HL),A / RET
    // (77h can't be typed in a REM, so it is recognised as machine code)
    const string Code = "\\2A\\0C\\40\\23\\3E\\08\\77\\C9";

    public static int Main()
    {
        // 1. nothing to keep: the usual layout, byte for byte as before
        var plain = C("10 PRINT 1\n");
        Check("no machine code: code line 1 at 16514, RAND USR 16514 in line 10", plain.Success && plain.KeptBytes == 0 && plain.CodeStart == 16514 &&
            LineNo(plain.PFile, 0x407D) == 1);

        // 2. machine code in line 1: kept exactly, compiled code after it
        var r = C("1 REM " + Code + "\n10 RAND USR 16514\n20 PRINT 1\n");
        int keptLen = 4 + 1 + 8 + 1;                                  // header, REM, code, NEWLINE
        Check("line 1 is kept", r.Success && r.KeptBytes == keptLen, Msgs(r));
        Check("its bytes are unchanged, still at 16514", r.Success && r.PFile.Skip(0x4082 - 0x4009).Take(8).SequenceEqual(new byte[] { 0x2A, 0x0C, 0x40, 0x23, 0x3E, 0x08, 0x77, 0xC9 }));
        Check("the compiled code is in line 2, after it", r.Success && r.CodeLine == 2 && LineNo(r.PFile, 0x407D + keptLen) == 2 && r.CodeStart == 0x407D + keptLen + 5);
        var pf = r.Success ? PFile.Load(r.PFile) : null;
        var start = pf == null ? null : pf.Lines.FirstOrDefault(l => l.Number == 10);
        Check("line 10 is RAND USR <the compiled code's address>, and auto-runs", start != null && pf.AutoRunLine != null && pf.AutoRunLine.Number == 10 &&
            Basic81.Detokenize(start.Body, new DetokOptions()).Text.Trim() == "RAND USR " + r.CodeStart);
        Check("the summary says what was kept", r.Success && r.Summary.Contains("Kept line 1 exactly as written") && r.Summary.Contains("USR 16514"));

        // 3. lines before the machine code line are kept too (their sizes fix its address)
        var r2 = C("1 REM HELLO\n2 LET A=1\n3 REM " + Code + "\n10 RAND USR 16540\n");
        Check("lines up to the machine code line are all kept", r2.Success && r2.CodeLine == 4 && PFile.Load(r2.PFile).Lines.Take(3).Select(l => l.Number).SequenceEqual(new[] { 1, 2, 3 }), Msgs(r2));

        // 4. a REM of ordinary text that a fixed PEEK reads is data: kept
        var r3 = C("1 REM ABC\n10 PRINT PEEK 16514\n");
        Check("a REM read with PEEK 16514 is kept (data)", r3.Success && r3.KeptBytes > 0 && r3.CodeLine == 2, Msgs(r3));
        var r4 = C("1 REM JUST A COMMENT, RND\n10 PRINT 1\n");
        Check("a REM that is only a comment is not kept (even with RND in it)", r4.Success && r4.KeptBytes == 0 && r4.CodeLine == 1);

        // 5. warnings
        var w1 = C("10 RAND USR 16514\n");
        Check("USR 16514 with no machine code in the listing: a warning", w1.Diagnostics.Any(d => !d.IsError && d.Message.Contains("no REM line holding machine code")), Msgs(w1));
        var w2 = C("1 REM " + Code + "\n10 PRINT 1\n", new Options { CodeLine0 = true, MakeListing = false });
        Check("machine code in line 0 is turned off (warning), code goes in line 2", w2.Success && w2.CodeLine == 2 && w2.Diagnostics.Any(d => d.Message.Contains("line 0 is turned off")), Msgs(w2));
        var w3 = C("1 REM \\2A\\10\\40\\C9\n10 RAND USR 16514\n");   // LD HL,(VARS) / RET
        Check("machine code using VARS: a warning", w3.Diagnostics.Any(d => d.Message.Contains("VARS")), Msgs(w3));

        // 6. lines written as \hh byte codes
        string esc = Basic81.DecodeEscapedLines("1040 \\F5\\C1\\23\\7E\\83\\60\\00\\00\\00\\1A\\1E\\7E\\82\\00\\00\\00\\00\\19\\0B\\29\\37\\34\\35\\0B\\00\\00");
        Check("a line in byte codes is read as BASIC", esc.Trim() == "1040 PRINT AT 7,2;\"DROP\"", esc);
        var e1 = C("1040 \\F5\\C1\\23\\7E\\83\\60\\00\\00\\00\\1A\\1E\\7E\\82\\00\\00\\00\\00\\19\\0B\\29\\37\\34\\35\\0B\\00\\00\n");
        Check("... and compiles", e1.Success, Msgs(e1));

        // 7. long strings: only when needed
        string lit = new string('A', 300);
        var l1 = C("10 LET A$=\"" + lit + "\"\n20 PRINT LEN A$\n");
        var l0 = C("10 LET A$=\"ABC\"\n20 PRINT LEN A$\n");
        Check("a 300-character literal compiles (long strings)", l1.Success, Msgs(l1));
        var d1 = l1.Success ? Decompiler.Run(PFile.Load(l1.PFile), "l1") : null;
        Check("... and the decompiler reads the capacity back (300 + 255) and verifies", d1 != null && d1.Recovered.LongStrings && d1.Recovered.Options.MaxString == 555 && d1.Recovered.Verified);
        var d0 = l0.Success ? Decompiler.Run(PFile.Load(l0.PFile), "l0") : null;
        Check("short strings stay as before (no long strings)", d0 != null && !d0.Recovered.LongStrings && d0.Recovered.Options.MaxString == 255 && d0.Recovered.Verified);
        var l2 = C("10 DIM A$(2,300)\n20 LET A$(2)=\"X\"\n30 PRINT LEN A$(2)\n");
        Check("a DIM'd string over 255 compiles", l2.Success, Msgs(l2));

        // 8. older versions: the decompiler checks their programs as they were compiled
        var oldOpt = new Options { OldUsr = true, NoSyncPos = true, MakeListing = false };
        var o1 = C("10 PRINT USR 16514\n20 PRINT PEEK 16396\n", oldOpt);
        var od = o1.Success ? Decompiler.Run(PFile.Load(o1.PFile), "old") : null;
        Check("a program compiled the 0.9.2 way (old USR, no DF_CC sync) still verifies", od != null && od.Recovered.Options.OldUsr && od.Recovered.Options.NoSyncPos && od.Recovered.Verified);

        // 9. the decompiler puts kept lines back
        var dk = Decompiler.Run(PFile.Load(r.PFile), "kept");
        Check("decompiled: line 1 comes back exactly, the BASIC verifies", dk.Recovered.Verified && dk.Recovered.KeptLines.SequenceEqual(new[] { 1 }) &&
            dk.Recovered.Listing.Contains("1 REM " + Code), dk.Recovered.Listing.Split('\n').FirstOrDefault(x => x.StartsWith("1 ")) ?? "");
        Check("... and its machine code is traced from the USR in the compiled program", dk.Code.Entries.Any(x => x.Address == 16514 && x.Source.Contains("compiled program")));
        var rb = dk.Recovered.Success ? C(dk.Recovered.Listing) : null;
        Check("... and the rebuilt BASIC compiles to the same .p file", rb != null && rb.Success && rb.PFile.SequenceEqual(r.PFile));

        Console.WriteLine(fails == 0 ? "all OK" : fails + " failure(s)");
        return fails == 0 ? 0 : 1;
    }
}
