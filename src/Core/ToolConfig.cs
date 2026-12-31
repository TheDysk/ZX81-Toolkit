// =====================================================================================
//  ToolConfig.cs - settings shared by the tools (the emulator to run programs in)
// -------------------------------------------------------------------------------------
//  Stored as a small INI file, ZX81Toolkit.ini, next to the .exe files, e.g.
//
//      [Emulator]
//      Path=C:\EightyOne\EightyOne.exe
//      Arguments="{file}"
//
//  {file} is replaced by the full path of the .p file to run. If the folder of the .exe
//  files can't be written to (e.g. under Program Files), the settings go to
//  %APPDATA%\ZX81Toolkit\ZX81Toolkit.ini instead. The ZX81TOOLKIT_INI environment
//  variable, if set, names the file to use (the tests use this).
//
//  In earlier versions the file was ZX81Toolset.ini (in %APPDATA%\ZX81Toolset), with the
//  ZX81TOOLSET_INI variable. Those are still read if there is no new file, so the
//  emulator set up with an older version is kept; saving writes the new name.
// =====================================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ZX81Compiler
{
    public class ToolConfig
    {
        /// <summary>The emulator program, e.g. C:\EightyOne\EightyOne.exe ("" = not set up).</summary>
        public string EmulatorPath = "";
        /// <summary>Its command line; {file} becomes the .p file's path.</summary>
        public string EmulatorArgs = DefaultArgs;
        /// <summary>The ZX81 ROM file (8K), for running programs in the Toolkit itself
        /// (the decompiler's "make a control file"). Not supplied: it is copyright.</summary>
        public string RomPath = "";
        public const string DefaultArgs = "\"{file}\"";
        public const string FileName = "ZX81Toolkit.ini";
        const string OldFileName = "ZX81Toolset.ini", OldFolder = "ZX81Toolset";   // earlier versions
        const string EnvVar = "ZX81TOOLKIT_INI", OldEnvVar = "ZX81TOOLSET_INI";

        /// <summary>The file named by ZX81TOOLKIT_INI (or the older ZX81TOOLSET_INI), if set.</summary>
        static string EnvPath()
        {
            string env = Environment.GetEnvironmentVariable(EnvVar);
            if (string.IsNullOrEmpty(env)) env = Environment.GetEnvironmentVariable(OldEnvVar);
            return string.IsNullOrEmpty(env) ? null : env;
        }

        /// <summary>Where the settings are written to (and read from, once they exist).</summary>
        public static string ConfigPath()
        {
            string env = EnvPath();
            if (env != null) return env;
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FileName);
            if (File.Exists(local)) return local;
            string roaming = AppDataPath();
            if (File.Exists(roaming)) return roaming;
            return local;
        }

        /// <summary>Where the settings are read from: as ConfigPath, but if there is no
        /// ZX81Toolkit.ini yet, an older ZX81Toolset.ini next to the programs or in
        /// %APPDATA%\ZX81Toolset.</summary>
        static string ReadPath()
        {
            string path = ConfigPath();
            if (File.Exists(path) || EnvPath() != null) return path;
            string oldLocal = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, OldFileName);
            if (File.Exists(oldLocal)) return oldLocal;
            string oldRoaming = Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), OldFolder), OldFileName);
            if (File.Exists(oldRoaming)) return oldRoaming;
            return path;
        }

        static string AppDataPath()
        {
            return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZX81Toolkit"), FileName);
        }

        /// <summary>Read the settings (defaults if there is no file or it can't be read).</summary>
        public static ToolConfig Load()
        {
            var c = new ToolConfig();
            try
            {
                string path = ReadPath();
                if (!File.Exists(path)) return c;
                string section = "";
                foreach (string raw in File.ReadAllLines(path))
                {
                    string l = raw.Trim();
                    if (l.Length == 0 || l.StartsWith(";") || l.StartsWith("#")) continue;
                    if (l.StartsWith("[")) { section = l.Trim(new[] { '[', ']' }).ToLowerInvariant(); continue; }
                    int eq = l.IndexOf('=');
                    if (eq < 0) continue;
                    string key = l.Substring(0, eq).Trim().ToLowerInvariant(), val = l.Substring(eq + 1).Trim();
                    if (section == "emulator" && key == "path") c.EmulatorPath = val;
                    else if (section == "emulator" && key == "arguments") c.EmulatorArgs = val;
                    else if (section == "rom" && key == "path") c.RomPath = val;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return c;
        }

        /// <summary>Write the settings. Returns the file written.</summary>
        public string Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("; Settings for the ZX81 BASIC Toolkit");
            sb.AppendLine("[Emulator]");
            sb.AppendLine("; the emulator to run .p files in (e.g. EightyOne.exe)");
            sb.AppendLine("Path=" + EmulatorPath);
            sb.AppendLine("; its command line: {file} is replaced by the .p file");
            sb.AppendLine("Arguments=" + EmulatorArgs);
            sb.AppendLine("[ROM]");
            sb.AppendLine("; the ZX81 ROM (an 8K file such as zx81.rom), for running programs to make a control file");
            sb.AppendLine("Path=" + RomPath);
            string path = ConfigPath();
            try { File.WriteAllText(path, sb.ToString()); return path; }
            catch (Exception e)
            {
                if (!(e is UnauthorizedAccessException) && !(e is IOException)) throw;
                if (EnvPath() != null) throw;
                // the program folder isn't writable: use the user's application data folder
                string alt = AppDataPath();
                Directory.CreateDirectory(Path.GetDirectoryName(alt));
                File.WriteAllText(alt, sb.ToString());
                return alt;
            }
        }

        /// <summary>The ZX81 ROM to use: the file given, else the setting, else ZX81_ROM in the
        /// environment, else zx81.rom next to the programs. Null if there is none.</summary>
        public static string FindRom(string given)
        {
            if (!string.IsNullOrEmpty(given)) return given;
            var c = Load();
            if (c.RomPath.Length > 0 && File.Exists(c.RomPath)) return c.RomPath;
            string env = Environment.GetEnvironmentVariable("ZX81_ROM");
            if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
            string local = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "zx81.rom");
            return File.Exists(local) ? local : null;
        }

        /// <summary>Is an emulator set up (and does the program exist)?</summary>
        public bool EmulatorReady { get { return EmulatorPath.Length > 0 && File.Exists(EmulatorPath); } }

        /// <summary>The command line for running a file.</summary>
        public string ArgumentsFor(string pfile)
        {
            string full = Path.GetFullPath(pfile);
            string a = string.IsNullOrEmpty(EmulatorArgs) ? DefaultArgs : EmulatorArgs;
            return a.Contains("{file}") ? a.Replace("{file}", full) : a + " \"" + full + "\"";
        }

        /// <summary>Start the emulator with a .p file. Throws InvalidOperationException
        /// with a message for the user if no emulator is set up or it can't be started.</summary>
        public Process RunInEmulator(string pfile)
        {
            if (EmulatorPath.Length == 0)
                throw new InvalidOperationException("No emulator is set up. Choose one with Options > Configure Emulator (or edit " + ConfigPath() + ").");
            if (!File.Exists(EmulatorPath))
                throw new InvalidOperationException("The emulator " + EmulatorPath + " can't be found. Choose it again with Options > Configure Emulator.");
            var psi = new ProcessStartInfo(EmulatorPath, ArgumentsFor(pfile))
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(EmulatorPath))
            };
            try { return Process.Start(psi); }
            catch (Exception e) { throw new InvalidOperationException("Could not start " + EmulatorPath + ": " + e.Message); }
        }

        /// <summary>Write a program to a temporary .p file (for running something that
        /// isn't saved, or was opened from another format). Returns the path.</summary>
        public static string TempP(byte[] p, string name)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ZX81Toolkit");
            Directory.CreateDirectory(dir);
            var safe = new StringBuilder();
            foreach (char ch in name ?? "program") safe.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            if (safe.Length == 0) safe.Append("program");
            string path = Path.Combine(dir, safe + ".p");
            File.WriteAllBytes(path, p);
            return path;
        }
    }
}
