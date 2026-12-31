// =====================================================================================
//  DecompilerCli.cs - command-line decompiler (zx81dc.exe)
// -------------------------------------------------------------------------------------
//  zx81dc program.p [options]
//    The input can also be a tape or another format: .wav (a recording of a ZX81 tape),
//    .tzx, .p81, or a ZX80 program (.o / .80, converted to ZX81 BASIC).
//    --txt  file   BASIC listing exactly as stored (default: program.txt)
//    --basic file  BASIC rebuilt from machine code, for programs made by the
//                  ZX81 BASIC compiler (default: program.bas when available)
//    --asm  file   machine code as an assembly listing (default: program.asm when found)
//    --p    file   a .p file made from the decompiled text (default: not made)
//    --p-from listing|basic   which text the .p is made from (default: basic if
//                  rebuilt, else listing)
//    --extract file  write the program as read from the input (e.g. a .wav) as a .p file
//    --ctl file    control file (LABEL / COMMENT / CODE / DATA, see ControlFile.cs);
//                  default: program.ctl next to the input, if there is one
//    --explain     explain the machine code in words in the .asm (Explain.cs)
//    --syntax s    the .asm for pasmo (default), sjasmplus or z88dk (AsmWriter.cs)
//    --html file   the machine code as a web page (HtmlListing.cs)
//    --make-ctl    run the program in the ZX81 ROM (--rom, --frames, --keys,
//                  --no-random-keys) and write program.ctl from what ran (Zx81Trace.cs)
//    --report      print the analysis report
//  Exit codes: 0 = done, 1 = could not read the file (a tape that can't be decoded is
//  reported with the [mm:ss.ms] time where it went wrong), 2 = bad arguments.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using System.Reflection;

// Version and description stored in the .exe (Windows: Properties > Details). Keep the
// version in step with Versions.cs.
[assembly: AssemblyTitle("ZX81 Decompiler (command line)")]
[assembly: AssemblyDescription("Turns ZX81 .p files back into BASIC listings and Z80 assembly")]
[assembly: AssemblyProduct("ZX81 BASIC Toolkit")]
[assembly: AssemblyCopyright("Copyright (c) Simon Round 2026")]
[assembly: AssemblyVersion("0.9.5.0")]
[assembly: AssemblyFileVersion("0.9.5.0")]

namespace ZX81Compiler
{
    public static class DecompilerCli
    {
        public static int Main(string[] args)
        {
            string input = null, ctlFile = null, extract = null, txt = null, basic = null, asm = null, pout = null, pFrom = null, html = null;
            bool report = false, makeCtl = false;
            string rom = null;
            var asmOpts = new AsmOptions();
            var trace = new TraceOptions();
            var audio = new AudioOptions();
            try
            {
                for (int i = 0; i < args.Length; i++)
                {
                    switch (args[i].ToLowerInvariant())
                    {
                        case "--txt": txt = args[++i]; break;
                        case "--basic": basic = args[++i]; break;
                        case "--asm": asm = args[++i]; break;
                        case "--p": pout = args[++i]; break;
                        case "--p-from": pFrom = args[++i].ToLowerInvariant(); break;
                        case "--report": report = true; break;
                        case "--explain": asmOpts.Explain = true; break;
                        case "--html": html = args[++i]; break;
                        case "--make-ctl": makeCtl = true; break;
                        case "--rom": rom = args[++i]; break;
                        case "--frames": trace.Frames = int.Parse(args[++i]); break;
                        case "--no-random-keys": trace.RandomKeys = false; break;
                        case "--keys":
                            foreach (var k in args[++i].Split(','))
                            {
                                var kv = k.Split(':');
                                trace.Keys.Add(new KeyValuePair<int, string>(int.Parse(kv[0]), kv[1].Trim().ToUpperInvariant()));
                            }
                            break;
                        case "--syntax":
                        {
                            var sy = AsmOptions.ParseSyntax(args[++i]);
                            if (sy == null) { Console.WriteLine("--syntax takes pasmo, sjasmplus or z88dk"); return 2; }
                            asmOpts.Syntax = sy.Value; break;
                        }
                        case "--extract": extract = args[++i]; break;
                        case "--ctl": ctlFile = args[++i]; break;
                        case "--wav-threshold": audio.Threshold = Percent(args[++i]); break;
                        case "--wav-hysteresis": audio.Hysteresis = Percent(args[++i]); break;
                        case "--wav-invert": audio.Invert = true; break;
                        case "-h": case "--help": case "/?": case "-?": case "--?": Usage(); return 0;
                        case "--version": Console.WriteLine("zx81dc - ZX81 Decompiler " + Versions.Show(Versions.Decompiler)); return 0;
                        default:
                            if (input != null) { Console.WriteLine("Unexpected argument: " + args[i]); return 2; }
                            input = args[i]; break;
                    }
                }
            }
            catch (IndexOutOfRangeException) { Console.WriteLine("An option is missing its file name."); return 2; }
            catch (FormatException) { Console.WriteLine("--wav-threshold and --wav-hysteresis take a percentage, e.g. --wav-threshold 10"); return 2; }
            if (audio.Problem() != null) { Console.WriteLine("Audio options: " + audio.Problem() + "."); return 2; }
            if (input == null) { Console.WriteLine("No input file. Use --? for a list of the options."); return 2; }

            PFile p;
            LoadedProgram lp;
            try { lp = TapeFormats.Load(input, audio); p = PFile.Load(lp.P); }
            catch (TapeDecodeException e) { Console.WriteLine("Could not read the tape in " + input + ": " + e.Message); return 1; }
            catch (Exception e) { Console.WriteLine("Could not read " + input + ": " + e.Message); return 1; }
            string name = Path.GetFileName(input);
            if (lp.Converted)
            {
                Console.WriteLine("Read " + name + " (" + lp.Format + "):");
                foreach (var n in lp.Notes) Console.WriteLine("  " + n);
            }
            if (extract != null)
            {
                File.WriteAllBytes(extract, lp.P);
                Console.WriteLine("Written " + extract + " (the program as read, " + lp.P.Length + " bytes)");
            }
            // the control file: --ctl, or program.ctl next to the input
            ControlFile ctl = null;
            try
            {
                if (ctlFile != null) ctl = ControlFile.Load(ctlFile);
                else { ctl = ControlFile.LoadSidecar(input); if (ctl != null) ctlFile = ControlFile.SidecarPath(input); }
            }
            catch (Exception e) { Console.WriteLine("Could not read the control file " + (ctlFile ?? ControlFile.SidecarPath(input)) + ": " + e.Message); return 1; }
            if (ctl != null)
            {
                Console.WriteLine("Control file " + ctlFile + ": " + ctl.Summary(false));
                foreach (var pr in ctl.Problems) Console.WriteLine("  Warning: " + pr);
            }
            if (makeCtl)
            {
                // run the program in the ZX81 ROM to find its code and data, and write program.ctl
                string romFile = ToolConfig.FindRom(rom);
                if (romFile == null)
                {
                    Console.WriteLine("--make-ctl needs the ZX81 ROM (8K), which isn't part of the Toolkit: give it with --rom file, " +
                                      "set it in the decompiler (Options > ZX81 ROM), or put zx81.rom next to the programs.");
                    return 2;
                }
                byte[] romBytes;
                try { romBytes = File.ReadAllBytes(romFile); }
                catch (Exception e) { Console.WriteLine("Could not read the ROM " + romFile + ": " + e.Message); return 1; }
                if (romBytes.Length < 0x2000) { Console.WriteLine(romFile + " isn't a ZX81 ROM (it should be 8192 bytes)."); return 1; }
                Console.WriteLine("Running " + name + " in the ZX81 ROM for " + trace.Frames + " frames (" + trace.Frames / 50 + " seconds" +
                                  (trace.RandomKeys ? ", pressing keys at random" : "") + ")...");
                var tr = Trace.Run(p, romBytes, trace);
                var made = tr.ToControlFile(p, ctl);
                string ctlOut = ctlFile ?? ControlFile.SidecarPath(input);
                File.WriteAllText(ctlOut, tr.Header(name, trace) + made.Save(name), new UTF8Encoding(false));
                Console.WriteLine("Written " + ctlOut + " (control file: " + made.Code.Count + " CODE and " + made.Data.Count + " DATA range(s)" +
                                  (ctl != null ? ", with the labels and comments kept" : "") + ")");
                Console.WriteLine("  " + tr.Runs + " run(s): " + string.Join("; ", tr.Endings.Distinct().Take(6)));
                foreach (var n in tr.Notes) Console.WriteLine("  " + n);
                ctl = made;
                ctlFile = ctlOut;
            }
            var r = Decompiler.Run(p, name, ctl, asmOpts);
            if (lp.Converted) r.Report = "Opened from " + name + " (" + lp.Format + "):\n  " + string.Join("\n  ", lp.Notes) + "\n\n" + r.Report;
            string stem = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(input)), Path.GetFileNameWithoutExtension(input));

            if (txt == null) txt = stem + ".txt";
            Write(txt, r.Listing, "listing");
            if (r.Basic != null) Write(basic ?? stem + ".bas", r.Basic, "rebuilt BASIC");
            else if (basic != null) Console.WriteLine("No BASIC to rebuild: the program wasn't made by the ZX81 BASIC compiler.");
            if (r.Asm != null) Write(asm ?? stem + ".asm", r.Asm, "machine code listing" + (asmOpts.Explain ? ", explained" : "") +
                                     (asmOpts.Syntax != AsmSyntax.Pasmo ? ", for " + asmOpts.Syntax.ToString().ToLowerInvariant() : ""));
            else if (asm != null) Console.WriteLine("No machine code found, so no .asm written.");
            if (html != null)
            {
                if (r.Code.Blocks.Count > 0) Write(html, HtmlListing.Build(p, r.Code, name, ctl), "machine code as a web page, explained");
                else Console.WriteLine("No machine code found, so no web page written.");
            }
            if (pout != null)
            {
                bool fromBasic = pFrom == "basic" || (pFrom == null && r.Basic != null);
                if (fromBasic && r.Basic == null) { Console.WriteLine("--p-from basic: there is no rebuilt BASIC for this file."); return 2; }
                var diags = new List<Diagnostic>();
                byte[] pb = r.MakeP(fromBasic ? r.Basic : r.Listing, diags, true, !fromBasic);
                foreach (var d in diags) Console.WriteLine(d);
                if (pb == null) { Console.WriteLine("The .p file was not made."); return 1; }
                File.WriteAllBytes(pout, pb);
                Console.WriteLine("Written " + pout + " (from the " + (fromBasic ? "rebuilt BASIC" : "listing") + ", " + pb.Length + " bytes)");
            }
            if (report) Console.WriteLine(r.Report);
            else
            {
                Console.WriteLine(p.Lines.Count + " BASIC lines. " + p.AutoRunDescription() + ".");
                foreach (var n in r.Code.Notes) Console.WriteLine("  " + n);
                foreach (var n in r.Recovered.Notes) Console.WriteLine("  " + n);
            }
            return 0;
        }

        static void Write(string path, string text, string what)
        {
            File.WriteAllText(path, text, new UTF8Encoding(false));
            Console.WriteLine("Written " + path + " (" + what + ")");
        }

        /// <summary>"10" or "10%" -> 0.10</summary>
        static double Percent(string s)
        {
            return double.Parse(s.TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture) / 100.0;
        }

        static void Usage()
        {
            Console.WriteLine("zx81dc - ZX81 Decompiler " + Versions.Show(Versions.Decompiler));
            Console.Write(
@"Usage: zx81dc input [options]

  input            a .p, .81 or .p81 file, a tape (.wav recording or .tzx image), or a
                   ZX80 program (.o, .80), which is converted to ZX81 BASIC

Output files (each defaults to the input's name with that extension):
  --txt file       the BASIC listing exactly as stored (always written)
  --basic file     for a program made by the ZX81 BASIC Compiler: the BASIC rebuilt from
                   its machine code. It starts with #FULL_FLOAT or #FLOAT_ISLANDS: how
                   the program was compiled to work out numbers, found from its code
                   (full floating point or float islands), so it compiles the same way;
                   and #CODE_LINE0 if the machine code was in line 0 (not line 1)
  --asm file       the machine code as a Z80 assembly listing (when there is any)
  --p file         also make a .p file from the text (not made unless asked)
  --html file      the machine code as a web page: explained, with links between the
                   routines, your .ctl labels and comments, and pictures of the data
  --p-from listing|basic   which text --p uses (default: basic if rebuilt, else listing)
  --extract file   write the program exactly as read (e.g. from a .wav) as a .p file

Making a control file by running the program (needs the ZX81 ROM, not included):
  --make-ctl       run the program in the ZX81 ROM, pressing keys at random, and write
                   program.ctl (or the --ctl file): CODE for every byte run as an
                   instruction, DATA for bytes the code used but never ran. LABEL and
                   COMMENT lines of a control file already there are kept. The new file
                   is then used for this decompile
  --rom file       the ZX81 ROM (8K). Default: the decompiler's setting, ZX81_ROM in the
                   environment, or zx81.rom next to the programs
  --frames N       how long to run it: N frames, 50 a second (default 3000: 1 minute)
  --keys list      keys to press, as frame:key,frame:key (e.g. 100:NL,200:5); a key is
                   a letter, digit, NL (NEWLINE) or SPACE (BREAK)
  --no-random-keys  press only the --keys keys

The machine code listing (.asm):
  --explain        explain each instruction in words beside it (what it does, ROM
                   routines and system variables by name, with the nearest BASIC), and
                   put a summary above each routine
  --syntax name    which assembler the .asm is for: pasmo (the default), sjasmplus or
                   z88dk (z88dk-z80asm). Each assembles it back to the same bytes

Control file (.ctl): program.ctl next to the input is used automatically, or:
  --ctl file       use this control file. One directive per line (; starts a comment):
                     LABEL addr name       name an address in the .asm (instead of Lxxxx)
                     COMMENT addr text     a comment line above that address
                     CODE start [end]      disassemble from start (and decode all of
                                           start..end): code that no USR reaches
                     DATA start length     bytes that are data, never code
                   Addresses: decimal (16514) or hex (4082h, 0x4082, $4082)

Reading .wav recordings that don't decode with the standard settings:
  --wav-threshold N   noise threshold, in % of the loudest sound (default 20): quieter
                      than this counts as silence. Lower it if the recording fades or
                      has a loud click; raise it if hiss is read as pulses
  --wav-hysteresis N  how far (in % of the signal) a level must swing to count
                      (default 15). Raise it for ripples on the pulses, lower it for
                      weak, rounded pulses
  --wav-invert        turn the recording upside down before reading it

Other options:
  --report         print the analysis report (includes how numbers are worked out)
  --version        show the version
  --?              show this list (also -?, /?, -h, --help)

The number mode needs no option: the decompiler reads it from the program.
Exit codes: 0 done, 1 the input can't be read (a tape that can't be decoded is reported
with the [mm:ss.ms] time where it went wrong), 2 bad arguments.
");
        }
    }
}
