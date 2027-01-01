# Feature list

Every feature of the five programs in the ZX81 BASIC Toolkit (version 0.9.5), one line each. How to use them is in the [README](README.md), every BASIC keyword is in [COMMAND_COVERAGE.md](COMMAND_COVERAGE.md), and known limits are in [KNOWN_ISSUES.md](KNOWN_ISSUES.md).

The Toolkit has five programs:

- **ZX81 BASIC Compiler** (`ZX81BasicCompiler.exe`): the compiler's window.
- **zx81c** (`zx81c.exe`): the compiler from the command line.
- **ZX81 Decompiler** (`ZX81Decompiler.exe`): the decompiler's window.
- **zx81dc** (`zx81dc.exe`): the decompiler from the command line.
- **.P Toolkit** (`ZX81PToolkit.exe`): for looking inside `.p` files and tapes, editing them and converting them.

## ZX81 BASIC Compiler

### Editing and opening

- Edit ZX81 BASIC listings in a text editor with a monospaced font.
- Open BASIC listings (`.txt`, `.bas`, `.b81`).
- Open a ZX81 program (`.p`, `.81`, `.p81`) or ZX80 program (`.o`, `.80`) and compile its BASIC.
- Open a tape, either a `.wav` recording or a `.tzx` image, and compile the program on it.
- Open a program made by this compiler and get its BASIC back (rebuilt from the machine code) to compile again.
- Open a file by dragging it onto the window.
- New, Save listing and Save listing as, in the File menu.
- Character palette beside the editor (F8): every ZX81 character, block graphic and inverse character, inserted with a click.
- Renumber lines with your own first line number and step; every `GOTO`, `GOSUB` and `RUN` is updated.
- Convert labels to line numbers, giving an ordinary listing from one that uses labels.

### Compiling

- Compile to `.p` (F5), or Compile to `.p` as… to choose the file name.
- Check syntax only (F7), without writing a file.
- Compile & Run (Ctrl+F5): compile, save and start your emulator with the program.
- Errors and warnings are listed with their line numbers; double-click one to go to that line.
- A summary after compiling: the size and address of the machine code and the variables, the memory used and left, and the `.p` file's size.
- A memory check: a program too big for the chosen RAM is reported, with the sizes of its parts.
- Also save the `.asm` listing of the generated Z80 code.

### Options

- Numbers: full floating point (as the ZX81; the default), float islands (fast whole numbers) or integer only.
- Output: machine code (compiled), or BASIC only (the listing as an ordinary, uncompiled ZX81 BASIC program).
- RAM: 16K (the default), 32K or 64K; 1K and 2K for BASIC only programs on an unexpanded ZX81.
- Auto-run after LOAD, on or off.
- BREAK (SPACE) stops the program, on or off (off is a little faster).
- Lower case in strings becomes inverse video, on or off.
- Machine code in line 0 instead of line 1, so it can't be edited by mistake on a ZX81.
- Max string length for string variables, 1 to 4096 characters.
- Configure emulator: choose the emulator program and its arguments, with `{file}` standing for the `.p` file.

### The BASIC it compiles

- Every ZX81 BASIC keyword: 31 statements, 23 functions and all the operators.
- Full floating point that gives exactly the ZX81's results, using the ZX81 ROM's own calculator.
- Float islands: fast whole-number arithmetic, with floating point only where an expression needs it.
- Integer only: whole numbers, with anything needing floating point reported as an error.
- Strings up to 255 characters, or up to 4096 with long strings, switched on by themselves when needed.
- Numeric arrays of 1 or 2 dimensions, and string arrays.
- String slicing in every form, including slices of literals and expressions, and assigning to slices.
- `GOTO` and `GOSUB` to a calculated line (`GOTO U`, `GOSUB T+50`), with missing lines going to the next one.
- `PRINT` with `AT`, `TAB`, commas and semicolons, numbers printed in the ZX81's format, and keyword characters printed as their words.
- `PLOT`, `UNPLOT`, `SCROLL`, `CLS`, `PAUSE`, `INKEY$`, `INPUT`, `RAND`, `RND`, `PEEK`, `POKE` and `USR`.
- `LPRINT`, `LLIST` and `COPY` for the ZX Printer; `SAVE`, `LOAD` and `NEW` through the ROM.
- `FAST` and `SLOW`.
- Reading the screen with `PEEK` of DF_CC and S_POSN, as on a ZX81.
- Machine code kept in a listing's own `REM` lines, so games that call it with `USR 16514` keep working.
- The ZX81's error reports for maths errors, `RETURN` without `GOSUB`, `NEXT` without `FOR`, runaway `GOSUB`s, `VAL`, `SAVE ""` and BREAK.
- Labels instead of line numbers (`@name:`, `GOTO @name`), and lines without numbers.
- Directives in the listing: `#FULL_FLOAT`, `#FLOAT_ISLANDS`, `#STRICT_INT`, `#LABELS`, `#BASIC_ONLY` and `#CODE_LINE0`.
- Listing escapes for any character: `\hh` hex codes, block graphics, `%` inverse, `""` for a quote and Unicode block characters.
- Extensions to ZX81 BASIC: `LET` can be left out, `IF … THEN 100` without `GOTO`, and lower-case keywords and names.

### Help

- How it works / Supported BASIC: the full guide to the compiler, in the Help menu.
- About: the version and contact details.

## zx81c (compiler command line)

- Compile a listing, program or tape: `zx81c input [output.p]`.
- Choose the number mode: `--float full`, `--float islands` or `--float int` (`--strict-int` is the same as `--float int`).
- Use labels and lines without numbers: `--labels`.
- Make ordinary BASIC instead of machine code: `--basic-only`.
- Put the machine code in line 0: `--line0`.
- Choose the RAM: `--ram 16`, `32` or `64` (and `1` or `2` with `--basic-only`).
- Don't auto-run after LOAD: `--no-autorun`.
- Leave out the BREAK check: `--no-break`.
- Make lower case in strings inverse video: `--lower-inverse`.
- Set the string capacity: `--maxstr N` (1 to 4096).
- Write the generated Z80 assembly listing too: `--asm file`.
- Start the emulator afterwards: `--run`, or `--emulator path` to name it.
- Show the version or the help: `--version`, `--?` (also `-?`, `/?`, `-h` and `--help`).
- Exit codes for scripts: 0 done, 1 errors in the program, 2 bad arguments, 3 the emulator couldn't start.

## ZX81 Decompiler

### Opening

- Open ZX81 programs (`.p`, `.81`, `.p81`), ZX80 programs (`.o`, `.80`), which are converted to ZX81 BASIC, and tapes (`.wav` recordings or `.tzx` images).
- Open a file by dragging it onto the window.
- When a tape can't be read, it says where in the recording it went wrong, as minutes, seconds and milliseconds.

### What it shows

- Listing tab: the BASIC exactly as stored, with anything that isn't text written as `\hh` codes, so it turns back into the same file.
- BASIC tab: for programs made by this compiler, the BASIC rebuilt from the machine code.
- The rebuilt BASIC is checked by compiling it again, and the report says "Verified" when it gives exactly the same machine code.
- The number mode, RAM size and machine code line are found from the program and written at the top of the rebuilt BASIC.
- Programs made by earlier versions of the compiler are recognised and checked against the way those versions compiled them.
- Machine code kept in a listing's own `REM` lines is put back exactly, and traced from the `USR` calls.
- Machine code tab: a Z80 disassembly of all the machine code found, with ROM routines and system variables named.
- Machine code is found by following every `USR` in the program: in `REM` lines, the variables area or after the display file.
- The bytes after `RST 28h` (calculator operations) and `RST 08h` (error reports) are explained.
- Explain the machine code (ticked at first): each instruction in plain English, with a summary above each routine and the nearest BASIC.
- Report tab: what was found and how, including the number mode and where a tape program started.
- Copy text from any tab.

### Saving

- Save the listing (`.txt`), the rebuilt BASIC (`.bas`) and the machine code (`.asm`).
- Assembler choice for the `.asm`: pasmo, sjasmplus or z88dk, each of which assembles it back to the same bytes.
- Save the machine code as a web page: explained, with links for every jump and call, and pictures of the data.
- Make a `.p` file from the Listing or BASIC tab, with your edits, optionally keeping the original screen and saved variables.

### Control files (.ctl)

- `program.ctl` next to the program is used by itself, to name addresses and add comments in the `.asm`.
- `LABEL`, `COMMENT`, `CODE` and `DATA` lines: names, comments, code no `USR` reaches, and bytes that are data.
- Load control file and Save control file, in the File menu.
- Right-click in the Machine code tab to rename a label or add a comment; the listing updates at once.
- You're asked to save the control file before changes would be lost.
- Make a control file by running the program (Tools menu): runs it in the ZX81 ROM with random keys and marks what it ran as `CODE` and `DATA`.
- You choose how long it runs and whether keys are pressed at random; your own labels and comments are kept.
- Set the ZX81 ROM file (Tools menu): your own 8K ROM, remembered for next time. It isn't included because it is copyright.

### Help

- How it works, in the Help menu: the full guide, including control files.
- About: the version and contact details.

## zx81dc (decompiler command line)

- Decompile a program or tape: `zx81dc input`, which writes the listing (`.txt`) and, when there is any, the rebuilt BASIC and the `.asm`.
- Choose each output file: `--txt file`, `--basic file`, `--asm file`.
- Make a `.p` from the text: `--p file`, with `--p-from listing` or `--p-from basic` to choose which text.
- Write the program exactly as read from a tape as a `.p`: `--extract file`.
- Explain the machine code in words in the `.asm`: `--explain`.
- Write the `.asm` for another assembler: `--syntax pasmo`, `sjasmplus` or `z88dk`.
- Write the machine code as a web page: `--html file`.
- Use a control file: `--ctl file` (or `program.ctl` next to the input, used by itself).
- Make a control file by running the program: `--make-ctl`, with `--rom file`, `--frames N`, `--keys list` and `--no-random-keys`.
- Read difficult `.wav` recordings: `--wav-threshold N`, `--wav-hysteresis N` and `--wav-invert`.
- Print the analysis report: `--report`.
- Show the version or the help: `--version`, `--?`.
- Exit codes for scripts: 0 done, 1 the input can't be read, 2 bad arguments.

## .P Toolkit

### Opening

- Open ZX81 programs (`.p`, `.81`, `.p81`), ZX80 programs (`.o`, `.80`) and tapes (`.wav` recordings or `.tzx` images).
- Open a file by dragging it onto the window.
- Import a BASIC listing (`.txt`, `.bas`) as ordinary ZX81 BASIC, with every line checked, then look at it, edit it, run it or save it.
- When importing, choose the RAM of the ZX81 it is for (1K, 2K or 16K and up), whether it auto-runs after LOAD, and whether lower case in strings becomes inverse video.
- Audio import options for difficult recordings: noise threshold, hysteresis, invert, and going back to the standard settings.

### Tabs

- Overview: the system variables in plain English, whether the program auto-runs, and the RAM it needs.
- Memory map, as a bar and a table, for a ZX81 with 1K, 2K, 4K, 16K, 32K or 64K.
- BASIC listing: ZX81 characters shown as they look on the screen (inverse video, block graphics, keywords).
- Show the hidden 5-byte numbers `{=value}` in the listing, with `!` where they differ from the digits shown.
- Edit a hidden number: double-click a `{=value}` to change the number the ZX81 really uses, without changing the digits shown.
- Show machine code in `REM` lines as Z80 instructions in the listing.
- Inject a binary file into a `REM` line (right-click the line); the system variables are worked out again for the new length.
- Screen: the saved display file drawn as a picture, collapsed or full size, at the size you choose.
- Screen editor: tick Draw, choose a character (or right-click the screen to pick one up), then click or drag to draw.
- Variables: the BASIC variables saved with the program, with their values.
- Hex / Z80 disassembly: a hex dump and disassembly side by side, with traced machine code in green.
- Go to an address in the hex view, in hex or decimal.
- Edit bytes: double-click a hex row to change the bytes.
- Decode everything as Z80: disassemble the whole program, not only the code that was traced.
- Graphics: memory shown as 8×8 tiles, to find character sets and graphics.
- Tile editor: click a tile, set or clear its dots, and Apply to write it back.
- Add tiles as a new `REM` line instead, choosing how many, or just the tile being edited, and leaving the original bytes alone.
- Copy from the tabs.

### Saving, exporting and running

- Save as `.p` (Ctrl+S), keeping every edit.
- Export the BASIC listing as text, with the same `\` escapes the compiler reads.
- Export a hex dump (`.txt`) or a Z80 disassembly (`.asm`).
- Export the screen as a picture (`.png`) or as text (`.txt`).
- Export cassette audio (`.wav`) to load into a real ZX81.
- Export a tape image (`.tzx`).
- Export the program with its tape name (`.p81`).
- Export the program for a ZX80 (`.o`).
- Play audio to a ZX81: plays the tape sound from the computer, with progress and Stop, so a real ZX81 can LOAD it.
- Run in emulator (Ctrl+F5): starts your emulator with the program.
- Configure emulator: the emulator program and its arguments.

### Help

- How it works, in the Help menu: the full guide to the .P Toolkit.
- About: the version and contact details.

## Shared by all the programs

- One settings file, `ZX81Toolkit.ini`, for the emulator, the ZX81 ROM file and the audio options (the old `ZX81Toolset.ini` is still read).
- Open dialogs can list every kind of file the program reads, or all files.
- Runs on Windows with .NET Framework 4 (part of Windows 10 and 11), and on Linux and macOS with Mono.
- Built from the source with `build.bat` (Windows) or `build.sh` (Linux and macOS); no other tools are needed.
- A test suite (`tests/run_tests.sh`) that checks compiled programs against the real ZX81 ROM's own BASIC.
