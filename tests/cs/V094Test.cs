// Tests for V0.9.4: spaces in variable names, keyword codes kept as one character,
// "" stored as code C0h, the GOSUB stack check, and the decompiler's check of
// programs made by V0.9.3 and earlier (Options.Pre094). The behaviour itself is
// compared with the ZX81's BASIC by tests/f10.bas in run_tests.sh.
// Prints one line per check and "all OK" (exit 0) or the number of failures (exit 1).
using System;
using System.Linq;
using ZX81Compiler;

public static class V094Test
{
    static int fails = 0;

    static void Check(string what, bool ok, string detail = "")
    {
        Console.WriteLine((ok ? "ok    " : "FAIL  ") + what + (!ok && detail.Length > 0 ? "  (" + detail + ")" : ""));
        if (!ok) fails++;
    }

    static CompileResult C(string text, Options o = null) { return Compiler.Compile(text, o ?? new Options { MakeListing = true }); }
    static string Msgs(CompileResult r) { return string.Join(" / ", r.Diagnostics.Select(d => d.ToString())); }
    static bool Contains(byte[] hay, byte[] needle)
    {
        for (int i = 0; i + needle.Length <= hay.Length; i++) if (hay.Skip(i).Take(needle.Length).SequenceEqual(needle)) return true;
        return false;
    }
    static RecoverResult D(CompileResult r) { return Decompiler.Run(PFile.Load(r.PFile), "t").Recovered; }

    public static int Main()
    {
        // 1. spaces in names, as the ZX81 ignores them
        var a = C("10 LET HIGH SCORE=1\n20 PRINT HIGH SCORE+HIGHSCORE\n");
        var b = C("10 LET HIGHSCORE=1\n20 PRINT HIGHSCORE+HIGHSCORE\n");
        Check("HIGH SCORE is the same variable as HIGHSCORE", a.Success && b.Success && a.PFile.SequenceEqual(b.PFile), Msgs(a));
        var a2 = C("10 LET SCORE 2=1\n20 PRINT SCORE2\n");
        var b2 = C("10 LET SCORE2=1\n20 PRINT SCORE2\n");
        Check("digits after a space belong to the name (SCORE 2)", a2.Success && b2.Success && a2.PFile.SequenceEqual(b2.PFile), Msgs(a2));
        var k = C("10 FOR I=1 TO N STEP 2\n20 NEXT I\n30 IF A THEN PRINT B\n");
        Check("names next to keywords are unchanged", k.Success, Msgs(k));

        // 2. keyword codes and "" in string literals
        var q = C("10 LET A$=\"X\"\"\\F5\"\n");
        Check("\"\" is stored as C0h and \\F5 as one character", q.Success && Contains(q.PFile, new byte[] { 0x3D, 0xC0, 0xF5 }));
        var qo = C("10 LET A$=\"X\"\"\\F5\"\n", new Options { Pre094 = true, MakeListing = false });
        Check("... and as V0.9.3 stored them with Pre094 (0Bh, the word spelled out)", qo.Success && Contains(qo.PFile, new byte[] { 0x3D, 0x0B, 0x00, 0x35, 0x37, 0x2E, 0x33, 0x39, 0x00 }));
        Check("printing uses rt_prtxt (keyword words)", q.Success && C("10 PRINT \"A\"\n").Listing.Contains("rt_prtxt:"));
        Check("... and the V0.9.3 routines with Pre094", C("10 PRINT \"A\"\n", new Options { Pre094 = true, MakeListing = true }).Listing.Contains("rt_prtxt:") == false);

        // 7 and 10. NEXT without FOR, GOSUB stack check
        var g = C("10 GOSUB 100\n20 LET U=100\n30 GOSUB U\n40 STOP\n100 RETURN\n");
        Check("every GOSUB checks the stack first (rt_gschk)", g.Success && g.Listing.Split('\n').Count(l => l.Contains("CALL rt_gschk")) == 2, Msgs(g));
        var go = C("10 GOSUB 100\n20 STOP\n100 RETURN\n", new Options { Pre094 = true, MakeListing = true });
        Check("... but not with Pre094", go.Success && !go.Listing.Contains("rt_gschk"));
        var n = C("10 FOR I=1 TO 2\n20 NEXT I\n");
        var ni = C("10 FOR I=1 TO 2\n20 NEXT I\n", new Options { Numbers = NumberMode.FloatIslands, MakeListing = true });
        Check("NEXT checks for its FOR (report 1), in both number modes", n.Success && n.Listing.Contains("fn_for:") && ni.Success && ni.Listing.Contains("nx_for:"));

        // decompiler: new programs, and programs made the V0.9.3 way
        string prog = "10 LET HIGH SCORE=2\n20 GOSUB 100\n30 PRINT \"Q\"\"\";CHR$ 245\n40 FOR I=1 TO 2\n50 NEXT I\n60 LPRINT \"\\F5\"\n70 STOP\n100 RETURN\n";
        foreach (var mode in new[] { NumberMode.FullFloat, NumberMode.FloatIslands })
        {
            var nw = C(prog, new Options { Numbers = mode, MakeListing = false });
            var dn = D(nw);
            Check("decompiled (" + mode + "): verified, not marked as an older program", dn.Verified && !dn.Options.Pre094);
            var od = C(prog, new Options { Numbers = mode, Pre094 = true, MakeListing = false });
            var dd = D(od);
            Check("compiled the V0.9.3 way (" + mode + "): recognised and verified", dd.Verified && dd.Options.Pre094);
            var rb = C(dn.Listing, new Options { MakeListing = false });
            Check("... the rebuilt BASIC compiles to the same .p (" + mode + ")", rb.Success && rb.PFile.SequenceEqual(nw.PFile));
        }

        Console.WriteLine(fails == 0 ? "all OK" : fails + " failure(s)");
        return fails == 0 ? 0 : 1;
    }
}
