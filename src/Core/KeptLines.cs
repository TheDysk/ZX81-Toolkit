// =====================================================================================
//  KeptLines.cs - machine code in REM lines, kept where it was (V0.9.3)
// -------------------------------------------------------------------------------------
//  Many ZX81 BASIC programs keep machine code (or data) in a REM line, usually line 1,
//  and call it with USR 16514. A compiled program is normally laid out as
//      1 REM <compiled code at 16514>  /  10 RAND USR 16514
//  which would put the compiled code where the program's own machine code was, so its
//  USR calls would run the compiled program instead.
//
//  So the compiler looks for REM lines holding machine code or data, and keeps them -
//  and every line before them, so their addresses don't move - byte for byte at the
//  start of the program. The compiled code goes in the next line, and the start line
//  runs it there:
//      1 REM <the program's machine code, still at 16514>
//      2 REM <compiled code, at 16514 + the kept lines' size>
//      10 RAND USR <that address>
//  The compiled program's USR 16514 (and any other address in the kept lines) then
//  calls the original machine code, as it did in BASIC. The kept lines are only data
//  to the compiled program: any BASIC in them is compiled as usual.
//
//  A REM line is kept when
//    - its text holds bytes that can't be typed in a REM (43h-7Fh: many Z80 opcodes;
//      the decompiler uses the same rule, Basic81.LooksLikeCode), or
//    - a USR, PEEK or POKE with a fixed address in the listing points inside it.
//  Machine code in line 0 (Options.CodeLine0) isn't possible then, and is turned off.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ZX81Compiler
{
    public static class KeptLines
    {
        /// <summary>Where things go in the compiled program's BASIC area.</summary>
        public class Layout
        {
            public byte[] Kept = new byte[0];   // the kept lines (number, length, body), exactly
            public int CodeLine = 1;            // the line holding the compiled code
            public int StartLine = 10;          // the line with RAND USR CodeStart
            public int CodeStart = 16514;       // the first byte of the compiled code
            public string Note = "";            // what was kept, for the summary
        }

        const int ProgStart = Compiler.ProgStart;

        /// <summary>Plan the layout. exactText is the numbered listing as written (with any
        /// \hh byte codes), lines the parsed program.</summary>
        public static Layout Plan(string exactText, List<BasicLine> lines, Options opt, List<Diagnostic> diags)
        {
            var lay = new Layout { CodeLine = opt.CodeLine0 ? 0 : 1 };

            // the fixed addresses the program uses
            var usr = new List<KeyValuePair<int, int>>();    // (address, BASIC line) of USR n
            var mem = new List<KeyValuePair<int, int>>();    // of PEEK n and POKE n
            foreach (var ln in lines)
                for (Stmt st = ln.Stmt; st != null; st = (st is IfStmt) ? ((IfStmt)st).Then : null)
                {
                    var pk = st as PokeStmt;
                    if (pk != null && pk.Addr is NumLit) mem.Add(new KeyValuePair<int, int>(((NumLit)pk.Addr).Value & 0xFFFF, ln.Number));
                    foreach (var e in CodeGen.StmtExprs(st)) Addresses(e, ln.Number, usr, mem);
                }

            // the program as the ZX81 holds it: each line's bytes and address
            List<KeyValuePair<int, byte[]>> tok;
            try { tok = Basic81.TokenizeProgram(exactText, new List<Diagnostic>()); }
            catch (Exception) { tok = new List<KeyValuePair<int, byte[]>>(); }
            var byNum = new SortedDictionary<int, byte[]>();
            foreach (var kv in tok) byNum[kv.Key] = kv.Value;        // a later line replaces an earlier one
            var order = byNum.ToList();
            var addr = new List<int>();
            int a = ProgStart;
            foreach (var kv in order) { addr.Add(a); a += 4 + kv.Value.Length; }

            // which REM lines hold machine code or data?
            int last = -1;
            var codeLines = new List<int>();
            for (int i = 0; i < order.Count; i++)
            {
                byte[] body = order[i].Value;
                if (body.Length < 2 || body[0] != 0xEA) continue;               // not a REM
                int from = addr[i] + 5, to = addr[i] + 4 + body.Length - 1;      // the REM's text
                bool code = Basic81.LooksLikeCode(body, 1, body.Length - 1);   // codes 43h-7Fh can't be typed
                if (!code) code = usr.Concat(mem).Any(u => u.Key >= from && u.Key < to);
                if (code) { last = i; codeLines.Add(order[i].Key); }
            }

            if (last < 0)
            {
                // nothing kept. A USR into where the compiled code goes can't work.
                foreach (var u in usr)
                    if (u.Key >= ProgStart && u.Key < ProgStart + 0x2000)
                        diags.Add(new Diagnostic { BasicLine = u.Value, Message = "USR " + u.Key + " calls machine code in the BASIC program area, but the listing has no REM line holding machine code there - " +
                            "the compiled program's own code is at 16514, so it would run that instead. Put the machine code in a REM line (line 1 for USR 16514), as in the original program." });
                return lay;
            }

            // keep every line up to the last one with machine code, exactly
            var kept = new List<byte>();
            for (int i = 0; i <= last; i++)
            {
                int n = order[i].Key; byte[] body = order[i].Value;
                kept.Add((byte)(n >> 8)); kept.Add((byte)n); kept.Add((byte)body.Length); kept.Add((byte)(body.Length >> 8));
                kept.AddRange(body);
            }
            lay.Kept = kept.ToArray();
            int lastNum = order[last].Key;
            lay.CodeLine = lastNum + 1;
            lay.StartLine = Math.Max(10, lay.CodeLine + 1);
            lay.CodeStart = ProgStart + lay.Kept.Length + 5;
            if (lay.StartLine > 9999)
            {
                diags.Add(new Diagnostic { IsError = true, BasicLine = lastNum, Message = "machine code is kept in lines up to " + lastNum + ", which leaves no line numbers for the compiled code after it" });
                return lay;
            }
            if (opt.CodeLine0)
                diags.Add(new Diagnostic { BasicLine = -1, Message = "machine code in line 0 is turned off: the program's own machine code is kept in line " +
                    (codeLines.Count == 1 ? codeLines[0].ToString() : string.Join(", ", codeLines)) + ", so the compiled code goes in line " + lay.CodeLine + " after it" });

            // say what was kept
            int keptEnd = ProgStart + lay.Kept.Length;
            var calls = usr.Where(u => u.Key >= ProgStart && u.Key < keptEnd).Select(u => u.Key).Distinct().OrderBy(x => x).ToList();
            string which = last == 0 ? "line " + order[0].Key : "lines " + order[0].Key + " to " + lastNum;
            lay.Note = "Kept " + which + " exactly as written (" + lay.Kept.Length + " bytes at " + ProgStart + "-" + (keptEnd - 1) + "), because " +
                (codeLines.Count == 1 ? "line " + codeLines[0] + " holds" : "lines " + string.Join(", ", codeLines) + " hold") + " machine code" +
                (calls.Count > 0 ? " (called with USR " + string.Join(", ", calls) + ")" : "") +
                ". The compiled program is in line " + lay.CodeLine + " from " + lay.CodeStart + ", started by RAND USR " + lay.CodeStart + " in line " + lay.StartLine + ".";

            // warnings
            foreach (var u in usr)
                if (u.Key >= keptEnd && u.Key < keptEnd + 0x2000)
                    diags.Add(new Diagnostic { BasicLine = u.Value, Message = "USR " + u.Key + " points past the kept machine code lines, into the compiled program's own code - it won't run the original machine code there" });
            for (int i = 0; i <= last; i++)
            {
                if (!codeLines.Contains(order[i].Key)) continue;
                string sv = UsesBasicState(order[i].Value);
                if (sv != null)
                    diags.Add(new Diagnostic { BasicLine = order[i].Key, Message = "the machine code in line " + order[i].Key + " seems to use the system variable " + sv +
                        ", which points into the BASIC program and its variables; a compiled program keeps its variables elsewhere, so this may not work as it does in BASIC" });
            }
            return lay;
        }

        /// <summary>Collect the fixed addresses of USR n and PEEK n in an expression.</summary>
        static void Addresses(Expr e, int line, List<KeyValuePair<int, int>> usr, List<KeyValuePair<int, int>> mem)
        {
            if (e == null) return;
            var f = e as Func;
            if (f != null)
            {
                if (f.Arg is NumLit && f.Name == "USR") usr.Add(new KeyValuePair<int, int>(((NumLit)f.Arg).Value & 0xFFFF, line));
                if (f.Arg is NumLit && f.Name == "PEEK") mem.Add(new KeyValuePair<int, int>(((NumLit)f.Arg).Value & 0xFFFF, line));
                Addresses(f.Arg, line, usr, mem);
                return;
            }
            var b = e as Binary; if (b != null) { Addresses(b.L, line, usr, mem); Addresses(b.R, line, usr, mem); return; }
            var u = e as Unary; if (u != null) { Addresses(u.A, line, usr, mem); return; }
            var r = e as RndN; if (r != null) { Addresses(r.N, line, usr, mem); return; }
            var na = e as NumArr; if (na != null) { foreach (var x in na.Index) Addresses(x, line, usr, mem); return; }
            var sv = e as StrVar; if (sv != null) { foreach (var x in sv.Args) { Addresses(x.From, line, usr, mem); Addresses(x.To, line, usr, mem); } return; }
            var se = e as SliceExpr; if (se != null) { Addresses(se.Base, line, usr, mem); Addresses(se.Arg.From, line, usr, mem); Addresses(se.Arg.To, line, usr, mem); }
        }

        /// <summary>Does the machine code read or write VARS, E_LINE, CH_ADD or PPC (an
        /// LD with that address)? Returns its name, or null.</summary>
        static string UsesBasicState(byte[] body)
        {
            var names = new Dictionary<int, string> { { 0x4010, "VARS" }, { 0x4014, "E_LINE" }, { 0x4016, "CH_ADD" }, { 0x4007, "PPC" } };
            // LD HL,(nn) / LD (nn),HL / ED-prefixed LD rr,(nn) and LD (nn),rr / LD A,(nn) / LD (nn),A
            var ops = new HashSet<int> { 0x2A, 0x22, 0x3A, 0x32 };
            var edOps = new HashSet<int> { 0x4B, 0x5B, 0x6B, 0x7B, 0x43, 0x53, 0x63, 0x73 };
            for (int i = 1; i + 2 < body.Length; i++)
            {
                int nn = body[i + 1] | body[i + 2] << 8;
                string name;
                if (!names.TryGetValue(nn, out name)) continue;
                if (ops.Contains(body[i]) || (edOps.Contains(body[i]) && i > 1 && body[i - 1] == 0xED)) return name;
            }
            return null;
        }
    }
}
