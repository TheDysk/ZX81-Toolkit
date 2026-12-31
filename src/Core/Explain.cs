// =====================================================================================
//  Explain.cs - plain-English explanations of Z80 machine code (V0.9.5)
// -------------------------------------------------------------------------------------
//  For people who don't read Z80 assembler: the decompiler's .asm listing and web page
//  can carry, beside each instruction, what it does in words ("A = the byte at HL",
//  "jump to L4090 if not 0 (not equal)"), what each ROM routine and system variable is
//  for, with the nearest BASIC where there is one ("CALL CLS: clear the screen = CLS"),
//  and above each routine a summary of what it uses: ROM routines, system variables,
//  the keyboard, the screen, loops, and the routines it calls.
//
//  Line(ins, mem, label)        one instruction in words
//  Routines(p, ca, label)       the routines (entry points and CALL targets) with a
//                               summary of each: Routine.Summary() gives the lines
//  RomInfo / SysvarInfo         what a ROM routine / system variable is for
//
//  Everything works from the disassembler's own text (Z80Disasm.Decode), so names from
//  a control file appear as they do in the listing.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace ZX81Compiler
{
    /// <summary>What a ZX81 ROM routine does, and the nearest BASIC if there is one.</summary>
    public class RomRoutine
    {
        public string Name, What, Basic;
        public RomRoutine(string n, string w, string b = null) { Name = n; What = w; Basic = b; }
    }

    /// <summary>One routine of a program: where it starts, what it uses, and a summary.</summary>
    public class Routine
    {
        public int Start;
        public string Name;
        public readonly List<string> EntryNotes = new List<string>();   // "USR 16514", "called from 3 places"
        public readonly SortedSet<string> RomCalls = new SortedSet<string>();
        public readonly SortedSet<string> OwnCalls = new SortedSet<string>();
        public readonly SortedSet<string> SysvarsRead = new SortedSet<string>();
        public readonly SortedSet<string> SysvarsWritten = new SortedSet<string>();
        public readonly SortedSet<string> Ports = new SortedSet<string>();
        public readonly List<string> Basic = new List<string>();     // "CLS", "PRINT" ... in the order found
        public int Loops, Instructions, CalledFrom;
        public bool UsesCalculator, Prints, StopsWithReport, Returns, ScreenMemory, Copies, Fills;
        internal string Prev;           // the instruction before, while following
        public string Ending;           // how it finishes: "returns (RET)", "jumps on to L4100" ...

        /// <summary>The summary, one line each, without the leading "; ".</summary>
        public List<string> Summary()
        {
            var s = new List<string>();
            s.Add("Routine " + Name + (EntryNotes.Count > 0 ? " (" + string.Join("; ", EntryNotes) + ")" : "") +
                  ": " + Instructions + " instruction" + (Instructions == 1 ? "" : "s") + (Ending != null ? ", " + Ending : ""));
            if (Copies) s.Add(ScreenMemory ? "  Copies bytes in the screen memory: moves part of the picture (scrolling, or moving a shape)"
                                           : "  Copies bytes from one place in memory to another (LDIR / LDDR, or a loop)");
            if (Fills && !Copies) s.Add(ScreenMemory ? "  Fills part of the screen memory with one character" : "  Fills memory with one value");
            if (Basic.Count > 0) s.Add("  In BASIC terms: " + string.Join(", ", Basic.Distinct()));
            foreach (var r in RomCalls) s.Add("  Uses the ROM: " + r);
            if (UsesCalculator) s.Add("  Uses the ROM calculator (RST 28h) for arithmetic on floating-point numbers");
            if (Ports.Count > 0) foreach (var p in Ports) s.Add("  " + p);
            if (SysvarsRead.Count > 0) s.Add("  Reads system variables: " + string.Join(", ", SysvarsRead));
            if (SysvarsWritten.Count > 0) s.Add("  Changes system variables: " + string.Join(", ", SysvarsWritten));
            if (Loops > 0) s.Add("  Loops: " + Loops + " (jumps back to repeat instructions, like FOR ... NEXT or GOTO)");
            if (OwnCalls.Count > 0) s.Add("  Calls: " + string.Join(", ", OwnCalls));
            if (StopsWithReport) s.Add("  Can stop the program with an error report (RST 08h)");
            return s;
        }
    }

    public static class Explain
    {
        // ------------------------------------------------------------------
        //  ROM routines and system variables
        // ------------------------------------------------------------------
        /// <summary>What each named ROM routine (Z80Disasm.RomLabels) is for.</summary>
        public static readonly Dictionary<int, RomRoutine> RomInfo = new Dictionary<int, RomRoutine>
        {
            {0x0000, new RomRoutine("START", "the start of the ROM: resets the ZX81 (as switching it off and on)")},
            {0x0008, new RomRoutine("ERROR_1", "stop with an error report: the byte after RST 08h is the report code minus 1")},
            {0x0010, new RomRoutine("PRINT_A", "print the character in A at the print position", "PRINT CHR$ A;")},
            {0x0018, new RomRoutine("GET_CHAR", "read the BASIC character at CH_ADD into A")},
            {0x0020, new RomRoutine("NEXT_CHAR", "move CH_ADD on and read the next BASIC character into A")},
            {0x0028, new RomRoutine("FP_CALC", "use the ROM calculator: the bytes after RST 28h are its operations, ending with end-calc")},
            {0x0030, new RomRoutine("BC_SPACES", "make room for BC bytes in the workspace; DE = where")},
            {0x0038, new RomRoutine("INTERRUPT", "the display interrupt routine")},
            {0x0066, new RomRoutine("NMI", "the display routine run 50 times a second in SLOW mode")},
            {0x0207, new RomRoutine("SLOW_FAST", "switch to FAST or SLOW mode as CDFLAG asks")},
            {0x02BB, new RomRoutine("KEYBOARD", "read the keyboard: HL = which keys are down (FFFFh if none); DECODE turns it into a character", "INKEY$")},
            {0x02E7, new RomRoutine("SET_FAST", "switch to FAST mode if in SLOW mode (the picture goes while it works)")},
            {0x07BD, new RomRoutine("DECODE", "turn a KEYBOARD reading in BC into the key's character: HL points at its code", "INKEY$")},
            {0x08F5, new RomRoutine("PRINT_AT", "set the print position: B = line, C = column", "PRINT AT")},
            {0x0A2A, new RomRoutine("CLS", "clear the screen", "CLS")},
            {0x0F23, new RomRoutine("FAST", "FAST mode: no picture while the program runs", "FAST")},
            {0x0F2B, new RomRoutine("SLOW", "SLOW mode: the picture stays on while the program runs", "SLOW")},
            {0x0F32, new RomRoutine("PAUSE", "wait for the number of frames on the calculator stack, or a key", "PAUSE")},
            {0x0F46, new RomRoutine("BREAK_1", "test the BREAK key (SPACE): carry clear if it is pressed")},
            {0x0F4B, new RomRoutine("DEBOUNCE", "note that the key has been dealt with (debounce)")},
            {0x1E00, new RomRoutine("CHAR_SET", "the character set: 8 bytes (one per row of dots) for each of the 64 characters")},
            {0x02F6, new RomRoutine("SAVE", "save the program to tape", "SAVE")},
            {0x02FB, new RomRoutine("SAVE_NAMED", "save the program to tape with the name at DE", "SAVE")},
            {0x0340, new RomRoutine("LOAD", "load a program from tape", "LOAD")},
            {0x0343, new RomRoutine("LOAD_NAMED", "load the program named at DE from tape", "LOAD")},
            {0x03A8, new RomRoutine("NAME", "read a program name for SAVE or LOAD")},
            {0x03C3, new RomRoutine("NEW", "clear the program and the variables", "NEW")},
            {0x07F1, new RomRoutine("PRINT_CH", "print the character in A (as RST 10h)", "PRINT CHR$ A;")},
            {0x0851, new RomRoutine("LPRINT_CH", "send the character in A to the printer", "LPRINT CHR$ A;")},
            {0x0869, new RomRoutine("COPY", "copy the screen to the printer", "COPY")},
            {0x0871, new RomRoutine("COPY_BUFF", "print the printer buffer (one line) and clear it")},
            {0x0EC5, new RomRoutine("TEST_ROOM", "check there is room for BC more bytes (report 4 if not)")},
            {0x0F55, new RomRoutine("SCANNING", "work out the BASIC expression at CH_ADD")},
            {0x12C3, new RomRoutine("STK_STORE", "put a string (start DE, length BC) on the calculator stack")},
            {0x13F8, new RomRoutine("STK_FETCH", "take the last value off the calculator stack (a string: DE = start, BC = length)")},
            {0x151D, new RomRoutine("STACK_A", "put the number in A on the calculator stack")},
            {0x1520, new RomRoutine("STACK_BC", "put the number in BC on the calculator stack (what USR returns)")},
            {0x158A, new RomRoutine("FP_TO_BC", "take a number off the calculator stack into BC")},
            {0x15CD, new RomRoutine("FP_TO_A", "take a number off the calculator stack into A")},
            {0x15DB, new RomRoutine("PRINT_FP", "print the number on the calculator stack", "PRINT n;")},
            {0x199D, new RomRoutine("CALCULATE", "the ROM calculator itself")},
        };

        /// <summary>A ROM routine's description for a comment: "CLS: clear the screen (= CLS)".</summary>
        public static string RomText(int addr)
        {
            RomRoutine r;
            if (!RomInfo.TryGetValue(addr, out r)) return null;
            return r.Name + ": " + r.What + (r.Basic != null ? " (BASIC: " + r.Basic + ")" : "");
        }

        /// <summary>The system variable at an address (and what it is for), or null.</summary>
        public static SysVar SysvarAt(int addr)
        {
            foreach (var v in AllSysvars) if (addr >= v.Address && addr < v.Address + Math.Max(1, v.Size)) return v;
            return null;
        }

        static readonly SysVar[] AllSysvars = new[] {
            new SysVar(0x4000, 1, "ERR_NR", "the error report code minus 1 (FFh while running)", false),
            new SysVar(0x4001, 1, "FLAGS", "various flags used by the ROM", false),
            new SysVar(0x4002, 2, "ERR_SP", "where the stack goes back to after an error", true),
            new SysVar(0x4004, 2, "RAMTOP", "the top of the memory BASIC uses", true),
            new SysVar(0x4006, 1, "MODE", "the cursor mode (K, L, F, G)", false),
            new SysVar(0x4007, 2, "PPC", "the number of the BASIC line being run", false),
        }.Concat(PFile.Sysvars.Where(v => !v.Name.StartsWith("("))).ToArray();

        // ------------------------------------------------------------------
        //  One instruction in words
        // ------------------------------------------------------------------
        static readonly Dictionary<string, string> Cond = new Dictionary<string, string> {
            {"NZ", "if not 0 (not equal)"}, {"Z", "if 0 (equal)"}, {"NC", "if no carry (not smaller)"}, {"C", "if carry (smaller)"},
            {"PO", "if parity odd (no overflow)"}, {"PE", "if parity even (overflow)"}, {"P", "if positive"}, {"M", "if negative"} };

        static readonly HashSet<string> Regs = new HashSet<string> {
            "A","B","C","D","E","H","L","I","R","F","AF","AF'","BC","DE","HL","SP","IX","IY","IXH","IXL","IYH","IYL" };

        static bool IsWordReg(string r) { return r.Length == 2 && r != "AF'" && "AF BC DE HL SP IX IY".Contains(r); }

        /// <summary>A number in the disassembler's style (0FFh, 05h, 16514) as decimal, or -1.</summary>
        static int Num(string s)
        {
            s = s.Trim();
            if (s.EndsWith("h", StringComparison.OrdinalIgnoreCase))
            {
                int v;
                if (int.TryParse(s.Substring(0, s.Length - 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return v;
                return -1;
            }
            int d;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out d) ? d : -1;
        }

        /// <summary>An operand in words. word: a 16-bit value is meant (LD HL,(nn) reads 2 bytes).</summary>
        static string Op(string op, bool word, int iyBase = 0x4000)
        {
            op = op.Trim();
            if (Regs.Contains(op)) return op;
            int n = Num(op);
            if (n >= 0) return n.ToString(CultureInfo.InvariantCulture);
            if (op.StartsWith("(") && op.EndsWith(")"))
            {
                string inner = op.Substring(1, op.Length - 2);
                if (inner == "HL" || inner == "BC" || inner == "DE" || inner == "SP")
                    return (word ? "the 2 bytes at " : "the byte at ") + inner;
                if (inner.StartsWith("IX") || inner.StartsWith("IY"))
                {
                    int d = 0;
                    if (inner.Length > 2) { d = Num(inner.Substring(3)); if (inner[2] == '-') d = -d; }
                    if (inner.StartsWith("IY"))
                    {
                        // on the ZX81 IY is always 4000h: (IY+n) is a system variable
                        var sv = SysvarAt(iyBase + d);
                        if (sv != null) return SvName(sv, iyBase + d);
                    }
                    return (word ? "the 2 bytes at " : "the byte at ") + inner.Substring(0, 2) + (d >= 0 ? "+" : "") + d;
                }
                // (address): a named system variable reads as its name
                if (SysvarNames.Contains(inner.Split('+')[0])) return inner;
                return (word ? "the 2 bytes at " : "the byte at ") + inner;
            }
            return op;   // a label
        }

        static string SvName(SysVar sv, int addr) { return addr == sv.Address ? sv.Name : sv.Name + "+" + (addr - sv.Address); }

        static readonly HashSet<string> SysvarNames = new HashSet<string>(AllSysvars.Select(v => v.Name));

        /// <summary>What the character code c is, for "A = 38 (the character A)".</summary>
        static string CharName(int c)
        {
            if (c < 0 || c > 255) return null;
            if (c == 0x76) return "NEWLINE";
            if (Charset.Tokens[c] != null) return "the keyword " + Charset.Tokens[c];
            int b = c & 0x7F;
            if (b >= 0x40) return null;
            string inv = (c & 0x80) != 0 ? "inverse " : "";
            if (b == 0) return inv + "space";
            if (b <= 0x0A) return inv + "graphic character";
            return inv + "\"" + Charset.Printable[b] + "\"";
        }

        /// <summary>One instruction in words, or null for data (DB). mem and the instruction's
        /// address give the context: the byte after RST 08h, a character printed next.</summary>
        public static string Line(Instr ins, byte[] mem)
        {
            if (ins == null || ins.Invalid) return null;
            string t = ins.Text.Trim();
            int sp = t.IndexOf(' ');
            string mn = sp < 0 ? t : t.Substring(0, sp);
            string rest = sp < 0 ? "" : t.Substring(sp + 1).Trim();
            var ops = SplitOps(rest);
            string a = ops.Count > 0 ? ops[0] : null, b = ops.Count > 1 ? ops[1] : null;
            string rom = ins.Target >= 0 ? RomText(ins.Target) : null;

            switch (mn)
            {
                case "LD":
                {
                    bool word = IsWordReg(a) || IsWordReg(b);
                    if (a == "I" && b == "A") return "I = A (the ZX81 keeps the character set's address in I: normally 1Eh)";
                    if (a == "R" && b == "A") return "R = A (the ZX81's display uses R to time each line)";
                    if (a == "A" && b == "R") return "A = R (a number that changes all the time: often used as a random number)";
                    if (a == "SP") return "SP = " + Op(b, true) + " (move the machine stack)";
                    string val = Op(b, word);
                    if (a.StartsWith("("))
                    {
                        string dest = Op(a, word);
                        if (dest.StartsWith("the ")) return "store " + val + " in " + dest;
                        return dest + " = " + val;
                    }
                    string s = a + " = " + val;
                    // a character that is printed straight after: name it
                    int n = Num(b);
                    if (a == "A" && n >= 0 && NextPrints(mem, ins.Addr + ins.Len)) { string cn = CharName(n); if (cn != null) s += " (" + cn + ")"; }
                    return s;
                }
                case "PUSH": return "save " + a + " on the stack";
                case "POP": return "take " + a + " back off the stack";
                case "EX":
                    if (a == "AF") return "swap AF with the spare AF' (the ZX81's display uses AF')";
                    if (a == "(SP)") return "swap " + b + " with the 2 bytes on top of the stack";
                    return "swap " + a + " and " + b;
                case "EXX": return "swap BC, DE and HL with the spare set (the ROM calculator uses them too)";
                case "ADD": return a + " = " + a + " + " + Op(b, IsWordReg(a));
                case "ADC": return a + " = " + a + " + " + Op(b, IsWordReg(a)) + " + carry";
                case "SUB": return "A = A - " + Op(a, false);
                case "SBC": return a + " = " + a + " - " + Op(b, IsWordReg(a)) + " - carry";
                case "AND": return a == "A" ? "test A: Z if it is 0 (and clear the carry)" : "A = A AND " + Op(a, false) + " (keep only the bits set in both)";
                case "OR": return a == "A" ? "test A: Z if it is 0 (and clear the carry)" : "A = A OR " + Op(a, false) + " (set the bits that are set in either)";
                case "XOR": return a == "A" ? "A = 0 (and clear the carry)" : "A = A XOR " + Op(a, false) + " (flip the bits that are set in " + Op(a, false) + ")";
                case "CP":
                {
                    string s = "compare A with " + Op(a, false) + ": Z if equal, carry if A is smaller";
                    int n = Num(a);
                    if (n >= 0) { string cn = CharName(n); if (cn != null && n >= 0x0B) s += " (" + n + " is " + cn + ")"; }
                    return s;
                }
                case "INC": return a.StartsWith("(") ? "add 1 to " + Op(a, false) : a + " = " + a + " + 1";
                case "DEC": return a.StartsWith("(") ? "take 1 from " + Op(a, false) : a + " = " + a + " - 1";
                case "JP":
                case "JR":
                    if (b == null)
                    {
                        if (a.StartsWith("(")) return "jump to the address in " + a.Trim('(', ')');
                        return "jump to " + a + (rom != null ? " (" + rom + ")" : "") + (ins.Target >= 0 && ins.Target <= ins.Addr ? " (back: a loop)" : "");
                    }
                    return "jump to " + b + " " + CondText(a) + (ins.Target >= 0 && ins.Target <= ins.Addr ? " (back: a loop)" : "");
                case "DJNZ": return "B = B - 1, and jump to " + a + " unless B is now 0 (a counted loop, like FOR ... NEXT)";
                case "CALL":
                    if (b == null) return "call " + a + (rom != null ? ": " + rom.Substring(rom.IndexOf(':') + 2) : "");
                    return "call " + b + " " + CondText(a) + (rom != null ? ": " + rom.Substring(rom.IndexOf(':') + 2) : "");
                case "RET": return a == null ? "return to where this routine was called from" : "return " + CondText(a);
                case "RETI": case "RETN": return "return from an interrupt";
                case "RST":
                {
                    int tgt = Num(a);
                    if (tgt == 0x08 && ins.Addr + 1 < mem.Length)
                    {
                        const string reports = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
                        int code = mem[ins.Addr + 1] + 1;
                        return "stop with error report " + (code >= 0 && code < reports.Length ? reports[code].ToString() : "?") + " (the next byte is its code)";
                    }
                    string r = RomText(tgt);
                    return r != null ? r.Substring(r.IndexOf(':') + 2) : "call the ROM at " + a;
                }
                case "NOP": return "do nothing (a short pause)";
                case "HALT": return "wait for the next interrupt (in SLOW mode, the next part of the picture)";
                case "DI": return "turn interrupts off";
                case "EI": return "turn interrupts on";
                case "IM": return "interrupt mode " + a;
                case "RLCA": return "rotate A left: bit 7 goes to bit 0 and the carry";
                case "RRCA": return "rotate A right: bit 0 goes to bit 7 and the carry";
                case "RLA": return "rotate A left through the carry (A = A * 2 + carry)";
                case "RRA": return "rotate A right through the carry";
                case "RLC": return "rotate " + Op(a, false) + " left: bit 7 goes to bit 0 and the carry";
                case "RRC": return "rotate " + Op(a, false) + " right: bit 0 goes to bit 7 and the carry";
                case "RL": return "rotate " + Op(a, false) + " left through the carry";
                case "RR": return "rotate " + Op(a, false) + " right through the carry";
                case "SLA": return "shift " + Op(a, false) + " left: multiply it by 2 (bit 7 goes to the carry)";
                case "SRA": return "shift " + Op(a, false) + " right, keeping its sign: divide it by 2";
                case "SRL": return "shift " + Op(a, false) + " right: divide it by 2 (bit 0 goes to the carry)";
                case "SLL": case "SLI": return "shift " + Op(a, false) + " left and set bit 0 (an undocumented instruction)";
                case "RLD": return "rotate the 4-bit halves of A and the byte at HL left";
                case "RRD": return "rotate the 4-bit halves of A and the byte at HL right";
                case "BIT": return "test bit " + a + " of " + Op(b, false) + ": Z if it is 0";
                case "SET": return "set bit " + a + " of " + Op(b, false) + " to 1";
                case "RES": return "set bit " + a + " of " + Op(b, false) + " to 0";
                case "NEG": return "A = 0 - A";
                case "CPL": return "A = 255 - A (flip every bit)";
                case "SCF": return "set the carry flag";
                case "CCF": return "flip the carry flag";
                case "DAA": return "adjust A after adding or subtracting decimal (BCD) digits";
                case "LDI": return "copy the byte at HL to DE, move both on by 1, BC = BC - 1";
                case "LDD": return "copy the byte at HL to DE, move both back by 1, BC = BC - 1";
                case "LDIR": return "copy BC bytes from HL to DE (forwards)";
                case "LDDR": return "copy BC bytes from HL to DE (backwards, from the end)";
                case "CPI": case "CPD": return "compare A with the byte at HL, move HL on, BC = BC - 1";
                case "CPIR": return "search forwards from HL, through up to BC bytes, for A (Z if found)";
                case "CPDR": return "search backwards from HL, through up to BC bytes, for A (Z if found)";
                case "INI": case "IND": case "INIR": case "INDR": return "read bytes from port C into memory at HL (B bytes)";
                case "OUTI": case "OUTD": case "OTIR": case "OTDR": return "send bytes from memory at HL to port C (B bytes)";
                case "IN":
                    if (b == null) return "read the port in BC, setting only the flags (an undocumented instruction)";
                    if (b == "(C)") return a + " = read the port in BC" + (a == "F" ? " (only the flags)" : "");
                    return "A = " + PortText(Num(b.Trim('(', ')')), true);
                case "OUT":
                    if (a == "(C)") return "send " + b + " to the port in BC";
                    return PortText(Num(a.Trim('(', ')')), false);
            }
            return null;
        }

        static string CondText(string cc) { string s; return Cond.TryGetValue(cc, out s) ? s : "if " + cc; }

        /// <summary>Is the next instruction RST 10h or CALL PRINT_CH (the character is printed)?</summary>
        static bool NextPrints(byte[] mem, int a)
        {
            if (a < 0 || a + 2 >= mem.Length) return false;
            return mem[a] == 0xD7 || (mem[a] == 0xCD && (mem[a + 1] | mem[a + 2] << 8) == 0x07F1) || (mem[a] == 0xCD && (mem[a + 1] | mem[a + 2] << 8) == 0x0851);
        }

        static string PortText(int port, bool input)
        {
            if (input)
            {
                if (port == 0xFE) return "read the keyboard (A chooses which half-rows: a key held down reads as 0 in bits 0-4)";
                if (port == 0xFB) return "read the ZX Printer";
                return "read port " + port;
            }
            if (port == 0xFD) return "turn the display interrupt (NMI) off";
            if (port == 0xFE) return "turn the display interrupt (NMI) on";
            if (port == 0xFF) return "end the TV picture's sync pulse";
            if (port == 0xFB) return "send to the ZX Printer";
            return "send A to port " + port;
        }

        /// <summary>The operands of an instruction's text: "A,(IX+05h)" -> "A", "(IX+05h)".</summary>
        static List<string> SplitOps(string s)
        {
            var r = new List<string>();
            if (s.Length == 0) return r;
            int depth = 0, st = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '(') depth++;
                else if (s[i] == ')') depth--;
                else if (s[i] == ',' && depth == 0) { r.Add(s.Substring(st, i - st).Trim()); st = i + 1; }
            }
            r.Add(s.Substring(st).Trim());
            return r;
        }

        // ------------------------------------------------------------------
        //  Routines and their summaries
        // ------------------------------------------------------------------
        /// <summary>The program's routines: its entry points (USR and the like) and the targets of
        /// its CALLs, each with what it uses, found by following its instructions to RET.</summary>
        public static List<Routine> Routines(PFile p, CodeAnalysis ca, Func<int, string> label)
        {
            byte[] mem = p.Mem;
            var starts = new SortedDictionary<int, Routine>();
            Func<int, Routine> get = a =>
            {
                Routine r;
                if (!starts.TryGetValue(a, out r))
                {
                    string n = label(a);
                    starts[a] = r = new Routine { Start = a, Name = n ?? ("L" + a.ToString("X4")) };
                }
                return r;
            };
            Func<int, bool> own = a => ca.InstrStarts.Contains(a) && a >= PFile.Base && a < 0x10000;
            foreach (var e in ca.Entries)
                if (own(e.Address)) get(e.Address).EntryNotes.Add(e.Source);
            // CALL targets in the program (and count the places each is called from)
            foreach (int a in ca.InstrStarts.OrderBy(x => x))
            {
                var ins = Z80Disasm.Decode(mem, a, label);
                if (ins.IsCall && ins.Target >= 0 && own(ins.Target)) get(ins.Target).CalledFrom++;
            }
            foreach (var r in starts.Values)
            {
                if (r.CalledFrom > 0) r.EntryNotes.Add("called from " + r.CalledFrom + " place" + (r.CalledFrom == 1 ? "" : "s"));
                Follow(r, mem, ca, label, starts);
            }
            return starts.Values.ToList();
        }

        /// <summary>Follow a routine from its start through its jumps (not into what it calls,
        /// nor into another routine) and note what it uses.</summary>
        static void Follow(Routine r, byte[] mem, CodeAnalysis ca, Func<int, string> label, SortedDictionary<int, Routine> starts)
        {
            var seen = new HashSet<int>();
            var todo = new Stack<int>();
            todo.Push(r.Start);
            var endings = new SortedSet<string>();
            while (todo.Count > 0)
            {
                int a = todo.Pop();
                while (true)
                {
                    if (seen.Contains(a) || !ca.InstrStarts.Contains(a)) break;
                    if (a != r.Start && starts.ContainsKey(a)) { endings.Add("goes on into " + starts[a].Name); break; }
                    seen.Add(a);
                    var ins = Z80Disasm.Decode(mem, a, label);
                    r.Instructions++;
                    Note(r, ins, mem);
                    if (ins.IsJump && ins.Target >= 0)
                    {
                        if (ins.Target <= a && seen.Contains(ins.Target)) r.Loops++;
                        if (ca.InstrStarts.Contains(ins.Target)) todo.Push(ins.Target);
                        else if (!ins.Continues) endings.Add("jumps to " + (label(ins.Target) ?? Z80Disasm.Hex(ins.Target, 4)));
                    }
                    if (!ins.Continues)
                    {
                        string t = ins.Text.Trim();
                        if (t.StartsWith("RET")) { r.Returns = true; endings.Add("returns (RET)"); }
                        else if (t.StartsWith("JP (")) endings.Add("jumps to the address in " + t.Substring(4).TrimEnd(')'));
                        else if (t.StartsWith("RST 08h")) endings.Add("stops with an error report");
                        break;
                    }
                    a += ins.Len;
                }
            }
            if (endings.Count > 0) r.Ending = string.Join(", ", endings);
        }

        static void Note(Routine r, Instr ins, byte[] mem)
        {
            string t = ins.Text.Trim();
            // copying memory: LDIR / LDDR, or LD A,(HL) then LD (DE),A (or the other way round)
            if (t == "LDIR" || t == "LDDR" || t == "LDI" || t == "LDD") r.Copies = true;
            if ((r.Prev == "LD A,(HL)" && t == "LD (DE),A") || (r.Prev == "LD A,(DE)" && t == "LD (HL),A")) r.Copies = true;
            if (t.StartsWith("LD (HL),") && !t.EndsWith("(HL)") && r.Loops >= 0 && r.Prev != "LD A,(DE)") r.Fills = true;
            r.Prev = t;
            if (ins.IsCall && ins.Target >= 0)
            {
                RomRoutine rr;
                if (RomInfo.TryGetValue(ins.Target, out rr))
                {
                    if (ins.Target == 0x0008) r.StopsWithReport = true;
                    else if (ins.Target == 0x0028) r.UsesCalculator = true;
                    else r.RomCalls.Add(rr.Name + " (" + rr.What + ")");
                    if (rr.Basic != null) r.Basic.Add(rr.Basic);
                    if (ins.Target == 0x0010 || ins.Target == 0x07F1) r.Prints = true;
                }
                else if (ins.Target >= PFile.Base) r.OwnCalls.Add(Z80Disasm.KnownLabel(ins.Target) ?? ins.Text.Substring(ins.Text.LastIndexOf(' ') + 1).Split(',').Last());
                else r.RomCalls.Add("the ROM at " + Z80Disasm.Hex(ins.Target, 4));
            }
            if (t.StartsWith("IN ") && t.Contains("(0FEh)")) { r.Ports.Add("Reads the keyboard directly (IN from port FEh)"); r.Basic.Add("INKEY$"); }
            if (t.StartsWith("IN ") && t.Contains("(C)")) r.Ports.Add("Reads a port (IN ...,(C): often the keyboard)");
            if (t.StartsWith("OUT (0FDh)")) r.Ports.Add("Turns the display off (OUT FDh: as FAST mode)");
            if (t.StartsWith("OUT (0FEh)")) r.Ports.Add("Turns the display on (OUT FEh: as SLOW mode)");
            // system variables: (nn) operands and (IY+d)
            int sv = -1;
            if (ins.Value >= 0x4000 && ins.Value < 0x407D && t.Contains("(")) sv = ins.Value;
            int iy = t.IndexOf("(IY");
            if (iy >= 0)
            {
                string inner = t.Substring(iy + 1, t.IndexOf(')', iy) - iy - 1);
                int d = inner.Length > 2 ? Num(inner.Substring(3)) : 0;
                if (inner.Length > 2 && inner[2] == '-') d = -d;
                sv = 0x4000 + d;
            }
            if (sv >= 0)
            {
                var v = SysvarAt(sv);
                if (v != null)
                {
                    bool write = t.StartsWith("LD (") || t.StartsWith("SET ") || t.StartsWith("RES ") || t.StartsWith("INC (") || t.StartsWith("DEC (");
                    (write ? r.SysvarsWritten : r.SysvarsRead).Add(v.Name);
                    if (v.Name == "D_FILE" && !write) { r.ScreenMemory = true; r.Basic.Add("PRINT AT (writing into the screen memory)"); }
                }
            }
        }

        /// <summary>The meaning of each system variable a program uses, for the listing's header:
        /// "D_FILE (400Ch): start of the display file (screen memory)".</summary>
        public static List<string> SysvarGlossary(IEnumerable<int> addresses)
        {
            var seen = new HashSet<string>();
            var r = new List<string>();
            foreach (int a in addresses.OrderBy(x => x))
            {
                var v = SysvarAt(a);
                if (v == null || !seen.Add(v.Name)) continue;
                r.Add(v.Name + " (" + Z80Disasm.Hex(v.Address, 4) + "): " + v.Meaning);
            }
            return r;
        }

        /// <summary>The meaning of each ROM routine a program calls, for the listing's header.</summary>
        public static List<string> RomGlossary(IEnumerable<int> addresses)
        {
            var r = new List<string>();
            foreach (int a in addresses.Distinct().OrderBy(x => x))
            {
                string s = RomText(a);
                if (s != null) r.Add(s + "  [" + Z80Disasm.Hex(a, 4) + "]");
            }
            return r;
        }
    }
}
