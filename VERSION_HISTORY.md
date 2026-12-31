# Version history

The changes in each version of the ZX81 BASIC Toolkit, newest first. Problems that are known but not yet fixed are listed in [KNOWN_ISSUES.md](KNOWN_ISSUES.md), and ideas for later versions in [ROADMAP.md](ROADMAP.md).

Every program in the toolkit (compiler, decompiler and .P Toolkit, GUI and command line) has the same version number.

---

## 0.9.5 (31 December 2026)

New tools in the decompiler for understanding machine code, especially for people who don't read Z80 assembler.

### New

- **Machine code explained in words.** Each instruction in the `.asm` listing can have what it does in plain English beside it, with a summary above each routine. This is on by default in the decompiler window (**Explain the machine code**) and `zx81dc --explain` on the command line.
  - Examples: "HL = D_FILE", "B = B - 1, and jump to L4096 unless B is now 0 (a counted loop, like FOR ... NEXT)", "call CLS: clear the screen (BASIC: CLS)", "test bit 7 of CDFLAG".
  - Each routine's summary covers where it is called from, how it ends, and the ROM routines, system variables and ports it uses. It also gives the loops, whether it copies or fills memory or works on the screen, and the nearest BASIC.
  - The listing starts with the ROM routines and system variables used, and what each is for.
  - See [Machine code explained in words](README.md#machine-code-explained-in-words-since-095).
- **The machine code as a web page** (**File → Save machine code as a web page**, `zx81dc --html file`): the explained listing as one page that opens in any browser. It has a contents list of routines, every jump and call as a link, ROM routines and system variables explained on hover, the control file's labels and comments, and pictures of the data (as ZX81 characters and as 8×8 tiles).
- **The `.asm` for other assemblers** (**Assembler** in the window, `zx81dc --syntax pasmo|sjasmplus|z88dk`). pasmo (the default) makes one binary. The sjasmplus and z88dk versions write one file per block. All three were tested with the real assemblers and give the same bytes.
- **Make a control file by running the program** (**Tools → Make a control file by running the program**, `zx81dc --make-ctl`).
  - The program runs in the ZX81 ROM inside the decompiler, with random key presses. Every byte it runs becomes `CODE`, and bytes its machine code uses but never runs become `DATA`. That finds code no `USR` reaches directly, such as code reached through jump tables.
  - It needs your own ZX81 ROM file (not included: it is copyright). Choose it once with **Tools → Set the ZX81 ROM file**, or use `--rom file`.
  - It runs on a new Z80 emulator in the Toolkit (the complete instruction set, documented and undocumented), checked against the test harness on 28 screens.

### Also

- The settings file (`ZX81Toolkit.ini`) has a `[ROM]` section for the ROM file.
- New tests: `tests/cs/V095Test.cs`, `tests/tracecheck.py` (the emulator against `run81.py`) and `tests/assemblers.py` (the `.asm` through pasmo, sjasmplus and z88dk-z80asm, those that are installed).
- ROADMAP.md items 13, 14 and 15 are done.

---

## 0.9.4 (26 December 2026)

Every ZX81 keyword was checked against the real ZX81 ROM; [COMMAND_COVERAGE.md](COMMAND_COVERAGE.md) lists them all and how each is compiled. These four differences were fixed:

### Fixed

- **Spaces in variable names.** The ZX81 ignores spaces in a name, so `HIGH SCORE` is the same variable as `HIGHSCORE`. The compiler stopped with an error; now it joins them as the ZX81 does.
- **Keyword characters print as their words.** `PRINT CHR$ 245` printed `?`; now it prints ` PRINT `, with the ZX81's spacing, for every keyword code (`RND`, `INKEY$`, `PI`, `AT` … `COPY`), on the screen and the printer. `PRINT CHR$ 118` prints `?` as on a ZX81 instead of starting a new line.
  - A keyword code in a string (`"\F5"`) is one character, as on a ZX81 (`LEN "\F5"` is 1); it used to be spelled out as letters.
  - `""` in a string is code 192, as on a ZX81, so `CODE` and comparisons with `CHR$ 192` give the ZX81's answers.
- **`NEXT` without `FOR`** stops with report 1, as on a ZX81, instead of carrying on.
- **A `GOSUB` that never returns** stops with report 4 (out of memory), as on a ZX81, instead of overwriting memory. Each `GOSUB` checks the stack first; ordinary programs, even ones nesting hundreds of `GOSUB`s, aren't affected.

### Also

- New test `f10`, compared with the ZX81's own BASIC in both number modes, and `tests/cs/V094Test.cs`.
- KNOWN_ISSUES.md lists the differences that remain: `VAL` and `INPUT` with variable names, `INPUT` limits, the screen scrolling when full, unchecked ranges, and `STR$` followed by a slice.
- The decompiler still checks programs made by 0.9.3 and earlier against the way they were compiled. Recompile them to get these changes.

---

## 0.9.3 (20 December 2026)

### New

- **Listings with their own machine code compile and keep it working.** Many games keep machine code in a `REM` in line 1 and call it with `USR 16514`. Before, the compiler dropped that line, so `USR 16514` called the compiled program itself and the game crashed. Now the compiler sees machine code in a `REM` (bytes that can't be typed in a `REM`, or an address the program calls with `USR` or reads with `PEEK`), keeps that line and the lines before it exactly as they were, at the same address, and puts the compiled code in the next line. The start line's `RAND USR` gets the compiled code's new address automatically. Nothing needs changing in the listing. See the README, [Listings with their own machine code](README.md#listings-with-their-own-machine-code-since-093).
  - *Machine code in line 0* is turned off for these listings, with a warning.
  - Warnings when `USR` goes somewhere that can't work: into the program area with no machine code found, past the kept lines, or machine code that reads the BASIC variables (VARS, E_LINE, CH_ADD, PPC).
- **Strings longer than 255 characters.** A string in quotes or a `DIM`'d string longer than 255 characters, or **Max string length** set above 255 (now up to 4096, `--maxstr`), switches the program to long strings. Programs that don't need them compile exactly as before. See [Strings longer than 255 characters](README.md#strings-longer-than-255-characters-since-093).
- **Lines written as `\hh` codes** (as the decompiler writes a line it can't show as text) are read as the BASIC they hold.
- **Decompiler:** puts kept machine code lines back exactly, traces their code from the `USR` calls in the compiled program, and reads long strings back. The rebuilt BASIC compiles to an identical `.p` file.
- **Test harness:** `run81.py` starts a program at its `RAND USR` address (or `--entry N`). New tests `f9` (long strings), `m1` (machine code kept in line 1) and `tests/cs/KeepTest.cs`.

### Changed

- **`USR` hands machine code the same registers as ZX81 BASIC**: BC the address, A its low byte, HL 1520h, carry clear. Some routines (ones using `ADC` or `SBC` straight away, for example) behaved differently when compiled. This applies to every program that uses `USR`; recompile programs made with 0.9.2 or earlier.
- **Full floating point:** `USR` gives 0 to 65535, as on the ZX81 (it gave −32768 to 32767). Float islands and integer only still wrap values over 32767.
- The decompiler still checks programs made by 0.9.2 and earlier against the way they were compiled.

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
