# Version history

The changes in each version of the ZX81 BASIC Toolkit, newest first. Problems that are known but not yet fixed are listed in [KNOWN_ISSUES.md](KNOWN_ISSUES.md), and ideas for later versions in [ROADMAP.md](ROADMAP.md).

Every program in the toolkit (compiler, decompiler and .P Toolkit, GUI and command line) has the same version number.

---

## 0.9.2 (19 December 2026)

### Fixed

- **Reading the screen with PEEK now works in compiled programs.** Many ZX81 games check for collisions by moving the print position and reading the character there:

  ```
  PRINT AT row,col;
  LET D=PEEK (PEEK 16398+256*PEEK 16399)
  ```

  On a ZX81, `PRINT` keeps the system variables DF_CC (16398, the screen address of the print position) and S_POSN (16441–16442, its column and line) up to date. Compiled programs kept their own print position and left those system variables alone, so the `PEEK` read the wrong place. In *Dino Jump*, for example, the dinosaur fell through the ground, couldn't jump, and lost every life within seconds. Compiled programs now copy the print position into DF_CC and S_POSN before each `PEEK` and `USR`, so they read the screen exactly as the ZX81's BASIC does, in all three number modes. Machine code called with `USR` sees the right position too.
  - Programs that use neither `PEEK` nor `USR` compile to exactly the same bytes as in 0.9.1.
  - Programs compiled with 0.9.1 that read the screen this way should be compiled again.
- **Decompiler:** understands the new code, and still checks programs made by 0.9.1 and earlier against the way they were compiled. Recompiling their rebuilt BASIC gives the fixed behaviour.

### Changed

- **Name:** the project is now called the **ZX81 BASIC Toolkit** everywhere (it was "ZX81 BASIC Toolset"): window titles, messages, documentation, tape descriptions and the release.
- **Settings file:** now `ZX81Toolkit.ini` (or `%APPDATA%\ZX81Toolkit\ZX81Toolkit.ini`), and the variable that can point at another file is now `ZX81TOOLKIT_INI`. An existing `ZX81Toolset.ini` is still read, so the emulator you set up is kept; the next save writes the new name.
- **Release workflow:** a release is built for tags starting with `V` as well as `v`. It can also be run by hand (**Actions → Release → Run workflow**) for a tag that already exists, and then adds the download zip to the existing release without changing its title or notes.

### Added

- `KNOWN_ISSUES.md` (problems and limits not yet fixed) and this version history.
- A plain-English explanation of float islands in the README, with a table of example results.
- `.gitignore`, which keeps the copyright ZX81 ROM and build output out of the repository.
- **Tests:** `f7` reads the screen through DF_CC and S_POSN, and `f8` stores `INKEY$` in a variable while a key is held. Both are compared with the ZX81 ROM's own BASIC, in full floating point and float islands. The test harness can now press keys for programs run as ordinary BASIC; its stand-in for the ROM's key decoder didn't do everything the real routine does.

### Removed

- Old source files from an earlier layout of the project, left directly in `src/` (such as `src/Runtime.cs`), and old generated files in `examples/`. Nothing used them, and the old `Runtime.cs` still had a random number routine that the copying audit had replaced.

---

## 0.9.1 (28 November 2026): first public preview

The first release on GitHub.

### Compiler (`ZX81BasicCompiler.exe`, `zx81c.exe`)

- Compiles ZX81 BASIC to Z80 machine code in a `.p` file, for a ZX81 with 16K, 32K or 64K of RAM.
- The machine code goes in a `REM` in line 1, run by `10 RAND USR 16514`. Line 0, which a ZX81 won't let you edit, is an option (`--line0`, `#CODE_LINE0`, or the **Machine code in line 0** box).
- Three number modes: **full floating point** (the default, behaving like the ZX81), **float islands** (fast whole numbers, with floating point only where an expression needs it), and **integer only**. Chosen with the Numbers box, `--float full|islands|int`, or `#FULL_FLOAT`, `#FLOAT_ISLANDS` or `#STRICT_INT` in the listing.
- **BASIC only output** (`--basic-only`, `#BASIC_ONLY`, or the Output box): puts the listing into a `.p` file as ordinary ZX81 BASIC, for any ZX81 from 1K up, checking every line and adding `LET` and `THEN GOTO` where the ZX81 needs them.
- `@label` line labels instead of line numbers, and Renumber Lines and Convert Labels tools.
- Character palette, Compile & Run in an emulator, and opening `.p` files and tapes to get their BASIC back.

### Decompiler (`ZX81Decompiler.exe`, `zx81dc.exe`)

- Rebuilds the BASIC of programs made by the compiler, in every number mode and with the code in line 1 or 0, and checks that it compiles back to the same program.
- Disassembles any ZX81 machine code, with ROM routines, system variables and calculator operations named.
- `.ctl` control files for labels, comments, and code and data areas.

### .P Toolkit (`ZX81PToolkit.exe`)

- Looks inside `.p` files: listing, variables, system variables, memory map, screen, hex editor with disassembly and a graphics ripper.
- Edits the screen and graphics characters, hidden numbers and REM machine code.
- Imports a BASIC text listing as a ready-to-load program.
- Reads `.wav` recordings, `.tzx`, `.p81` and ZX80 `.o` files; writes `.wav`, `.tzx`, `.p81` and `.o`, and plays the tape sound to a real ZX81.

Version 0.9 was the working number before the first release and wasn't published.
