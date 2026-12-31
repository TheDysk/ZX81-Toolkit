// =====================================================================================
//  AsmWriter.cs - the decompiler's assembly listing: one walk over the machine code,
//  written as an .asm file for an assembler, or as a web page (HtmlListing.cs)
// -------------------------------------------------------------------------------------
//  AsmWriter.Build walks the code blocks found by CodeFinder and makes a list of items
//  (block starts, labels, comments, instructions, data), with each instruction's
//  explanation (Explain.cs) and each routine's summary. Render writes it as an .asm file:
//
//      pasmo       (the default) ORG per block; pasmo --bin fills the gaps between them,
//                  so the binary matches memory from the first block to the last
//      sjasmplus   the same text with OUTPUT "<name>_<address>.bin" before each block,
//                  so each block is saved to its own file
//      z88dk       SECTION code_<address> before each ORG (z88dk-z80asm allows one ORG
//                  per section); z88dk-z80asm -b writes <name>_code_<address>.bin each
//
//  The Toolkit's own assembler (Z80Asm) reads the pasmo text. Every syntax assembles
//  back to the same bytes: tests/assemblers.py checks that with the real assemblers.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ZX81Compiler
{
    public enum AsmSyntax { Pasmo, Sjasmplus, Z88dk }

    public class AsmOptions
    {
        public AsmSyntax Syntax = AsmSyntax.Pasmo;
        /// <summary>Explain each instruction in words and summarise each routine (Explain.cs).</summary>
        public bool Explain;
        /// <summary>Name for the binary files the sjasmplus / z88dk listings write (no extension).</summary>
        public string OutputName;   // default: the program's name

        /// <summary>The syntax named by --syntax: pasmo, sjasmplus or z88dk (or null if none).</summary>
        public static AsmSyntax? ParseSyntax(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "pasmo": case "toolkit": return AsmSyntax.Pasmo;
                case "sjasmplus": case "sjasm": return AsmSyntax.Sjasmplus;
                case "z88dk": case "z80asm": case "z88dk-z80asm": return AsmSyntax.Z88dk;
            }
            return null;
        }
    }

    public enum AsmKind { Block, Label, Comment, Instr, Data, Summary }

    public class AsmItem
    {
        public AsmKind Kind;
        public int Addr, End;            // address; for a block or data line, the end (exclusive)
        public string Text;              // the label, comment, instruction or DB operands
        public string Bytes;             // "2A 0C 40" (instructions)
        public string Note;              // the comment after an instruction / DB (calculator codes ...)
        public string Explain;           // in words (with AsmOptions.Explain)
        public int Target = -1;          // jump / call target, for links
        public List<string> Lines;       // a routine summary
        public Routine Routine;
    }

    public class AsmListing
    {
        public readonly List<string> Header = new List<string>();
        public readonly SortedDictionary<int, string> Equs = new SortedDictionary<int, string>();
        public readonly List<AsmItem> Items = new List<AsmItem>();
        public List<Routine> Routines = new List<Routine>();
        public List<string> RomGlossary = new List<string>(), SysvarGlossary = new List<string>();
        /// <summary>Label of each address inside the blocks (for links).</summary>
        public readonly Dictionary<int, string> LabelAt = new Dictionary<int, string>();
        public PFile File;
        public string SourceName;
    }

    public static class AsmWriter
    {
        public static AsmListing Build(PFile p, CodeAnalysis ca, string sourceName, ControlFile ctl, AsmOptions opts)
        {
            opts = opts ?? new AsmOptions();
            var L = new AsmListing { File = p, SourceName = sourceName };
            var used = L.Equs;
            Func<int, bool> inBlock = x => ca.Blocks.Any(b => x >= b[0] && x < b[1]);
            Func<int, string> label = a =>
            {
                string cl;
                if (ctl != null && ctl.Labels.TryGetValue(a, out cl)) { if (!inBlock(a)) used[a] = cl; return cl; }   // the control file's name
                if (ctl != null && ctl.Labels.TryGetValue(a - 1, out cl) && !ca.Labels.Contains(a)) { if (!inBlock(a - 1)) used[a - 1] = cl; return cl + "+1"; }
                if (ca.Labels.Contains(a)) return "L" + a.ToString("X4");
                string k = Z80Disasm.KnownLabel(a);
                if (k != null && !k.EndsWith("+1")) { used[a] = k; return k; }
                if (k != null) { used[a - 1] = k.Substring(0, k.Length - 2); return k; }
                return null;
            };
            // routine summaries (labels they use are made the same way)
            var routines = opts.Explain ? Explain.Routines(p, ca, label) : new List<Routine>();
            L.Routines = routines;
            var routineAt = routines.ToDictionary(r => r.Start);
            var romCalled = new List<int>();
            var svUsed = new List<int>();

            foreach (var blk in ca.Blocks)
            {
                L.Items.Add(new AsmItem { Kind = AsmKind.Block, Addr = blk[0], End = blk[1], Text = p.Region(blk[0]) });
                int a = blk[0];
                while (a < blk[1])
                {
                    Routine rt;
                    if (routineAt.TryGetValue(a, out rt)) L.Items.Add(new AsmItem { Kind = AsmKind.Summary, Addr = a, Lines = rt.Summary(), Routine = rt });
                    string own = null;
                    if (ctl != null) ctl.Labels.TryGetValue(a, out own);
                    if (own != null) { L.Items.Add(new AsmItem { Kind = AsmKind.Label, Addr = a, Text = own }); L.LabelAt[a] = own; }
                    else if (ca.Labels.Contains(a)) { string n = "L" + a.ToString("X4"); L.Items.Add(new AsmItem { Kind = AsmKind.Label, Addr = a, Text = n }); L.LabelAt[a] = n; }
                    if (ca.InstrStarts.Contains(a))
                    {
                        var ins = Z80Disasm.Decode(p.Mem, a, label);
                        if (a + ins.Len <= blk[1])
                        {
                            AddComments(L, ctl, a, a + ins.Len);
                            var it = new AsmItem { Kind = AsmKind.Instr, Addr = a, End = a + ins.Len, Text = ins.Text, Target = ins.Target };
                            var bs = new StringBuilder();
                            for (int k = 0; k < ins.Len; k++) bs.Append(p.Mem[a + k].ToString("X2")).Append(' ');
                            it.Bytes = bs.ToString().TrimEnd();
                            if (opts.Explain) it.Explain = Explain.Line(ins, p.Mem);
                            if (ins.Target >= 0 && ins.Target < 0x4000 && (ins.IsCall || ins.IsJump)) romCalled.Add(ins.Target);
                            if (ins.Value >= 0x4000 && ins.Value < 0x407D) svUsed.Add(ins.Value);
                            if (ins.Text.Contains("(IY")) svUsed.Add(IyAddress(ins.Text));
                            L.Items.Add(it);
                            a += ins.Len;
                            continue;
                        }
                    }
                    // data: up to 8 bytes, stopping at the next label or instruction
                    var db = new List<string>();
                    int st = a;
                    do { db.Add(Z80Disasm.Hex(p.Mem[a], 2)); a++; }
                    while (a < blk[1] && db.Count < 8 && !ca.InstrStarts.Contains(a) && !ca.Labels.Contains(a) &&
                           (ctl == null || (!ctl.Labels.ContainsKey(a) && !ctl.Comments.ContainsKey(a))) && !routineAt.ContainsKey(a));
                    AddComments(L, ctl, st, a);
                    L.Items.Add(new AsmItem { Kind = AsmKind.Data, Addr = st, End = a, Text = string.Join(",", db),
                                              Note = ca.CalcBytes[st] ? Z80Disasm.CalcComment(p.Mem, st, a - st) : null });
                }
            }

            L.Header.Add("Machine code from " + sourceName);
            L.Header.Add("Disassembled by the ZX81 BASIC Toolkit decompiler.");
            L.Header.Add("");
            foreach (var e in ca.Entries) L.Header.Add("Entry: " + Z80Disasm.Hex(e.Address, 4) + " (" + e.Address + ") - " + e.Source);
            foreach (var n in ca.Notes) L.Header.Add(n);
            if (ctl != null)
            {
                L.Header.Add("Control file: " + ctl.Summary());
                foreach (var kv in ctl.Comments.Where(kv => !inBlock(kv.Key)))
                    foreach (var t in kv.Value) L.Header.Add(Z80Disasm.Hex(kv.Key, 4) + ": " + t);
            }
            if (opts.Explain)
            {
                L.RomGlossary = Explain.RomGlossary(romCalled);
                L.SysvarGlossary = Explain.SysvarGlossary(svUsed);
            }
            return L;
        }

        static int IyAddress(string t)
        {
            int i = t.IndexOf("(IY");
            string inner = t.Substring(i + 1, t.IndexOf(')', i) - i - 1);
            if (inner.Length <= 2) return 0x4000;
            int d = Convert.ToInt32(inner.Substring(3).TrimEnd('h', 'H'), 16);
            return 0x4000 + (inner[2] == '-' ? -d : d);
        }

        static void AddComments(AsmListing L, ControlFile ctl, int from, int to)
        {
            if (ctl == null) return;
            for (int a = from; a < to; a++)
            {
                List<string> c;
                if (ctl.Comments.TryGetValue(a, out c)) foreach (var t in c) L.Items.Add(new AsmItem { Kind = AsmKind.Comment, Addr = a, Text = t });
            }
        }

        // ------------------------------------------------------------------
        //  .asm text
        // ------------------------------------------------------------------
        public static string Render(AsmListing L, AsmOptions opts)
        {
            opts = opts ?? new AsmOptions();
            string name = opts.OutputName ?? System.IO.Path.GetFileNameWithoutExtension(L.SourceName ?? "program");
            var sb = new StringBuilder();
            foreach (var h in L.Header) sb.AppendLine(h.Length == 0 ? ";" : "; " + h);
            switch (opts.Syntax)
            {
                case AsmSyntax.Pasmo:
                    if (L.Items.Any(i => i.Kind == AsmKind.Block))
                        sb.AppendLine("; Assemble with: pasmo --bin " + name + ".asm " + name + ".bin  (the gaps between blocks are filled with 0)");
                    break;
                case AsmSyntax.Sjasmplus:
                    sb.AppendLine("; Written for sjasmplus: sjasmplus " + name + ".asm  (each block is saved to " + name + "_<address>.bin)");
                    break;
                case AsmSyntax.Z88dk:
                    sb.AppendLine("; Written for z88dk: z88dk-z80asm -b -o" + name + ".bin " + name + ".asm  (each block is saved to " + name + "_code_<address>.bin)");
                    break;
            }
            if (opts.Explain)
            {
                sb.AppendLine(";");
                sb.AppendLine("; Each instruction is explained in words after its address and bytes, and each routine");
                sb.AppendLine("; (where the program starts, and everything it CALLs) has a summary above it.");
                if (L.RomGlossary.Count > 0)
                {
                    sb.AppendLine(";");
                    sb.AppendLine("; ROM routines used:");
                    foreach (var g in L.RomGlossary) sb.AppendLine(";   " + g);
                }
                if (L.SysvarGlossary.Count > 0)
                {
                    sb.AppendLine(";");
                    sb.AppendLine("; System variables used:");
                    foreach (var g in L.SysvarGlossary) sb.AppendLine(";   " + g);
                }
            }
            sb.AppendLine();
            foreach (var kv in L.Equs) sb.AppendLine((kv.Value + "").PadRight(12) + "EQU " + Z80Disasm.Hex(kv.Key, 4));
            foreach (var it in L.Items)
            {
                switch (it.Kind)
                {
                    case AsmKind.Block:
                        sb.AppendLine();
                        sb.AppendLine("; ---- " + it.Text + " ----");
                        if (opts.Syntax == AsmSyntax.Sjasmplus) sb.AppendLine("        OUTPUT \"" + name + "_" + it.Addr.ToString("X4") + ".bin\"");
                        if (opts.Syntax == AsmSyntax.Z88dk) sb.AppendLine("        SECTION code_" + it.Addr.ToString("X4"));
                        sb.AppendLine("        ORG " + Z80Disasm.Hex(it.Addr, 4));
                        break;
                    case AsmKind.Summary:
                        sb.AppendLine();
                        foreach (var s in it.Lines) sb.AppendLine("; " + s);
                        break;
                    case AsmKind.Label: sb.AppendLine(it.Text + ":"); break;
                    case AsmKind.Comment: sb.AppendLine("        ; " + it.Text); break;
                    case AsmKind.Instr:
                        sb.Append("        ").Append(it.Text.PadRight(24)).Append("; ").Append(it.Addr.ToString("X4")).Append("  ");
                        if (opts.Explain && it.Explain != null) sb.Append(it.Bytes.PadRight(12)).Append("  ").Append(it.Explain);
                        else sb.Append(it.Bytes).Append(' ');
                        sb.AppendLine();
                        break;
                    case AsmKind.Data:
                        sb.Append("        DB ").Append(it.Text.PadRight(22)).Append("; ").Append(it.Addr.ToString("X4"));
                        if (it.Note != null) sb.Append("  " + it.Note);
                        sb.AppendLine();
                        break;
                }
            }
            if (!L.Items.Any(i => i.Kind == AsmKind.Block)) sb.AppendLine("; (no machine code found)");
            return sb.ToString();
        }
    }
}
