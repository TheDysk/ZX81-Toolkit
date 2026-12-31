# Known issues

Problems and limits in the current version of the ZX81 BASIC Toolkit (0.9.5) that are known but not fixed yet, with ways round them. Fixed problems move to [VERSION_HISTORY.md](VERSION_HISTORY.md).

Every ZX81 keyword, and how each one is compiled, is listed in [COMMAND_COVERAGE.md](COMMAND_COVERAGE.md). Some differences from ZX81 BASIC are deliberate, because they make compiled programs fast. Those are explained in the README under [Differences from ZX81 BASIC](README.md#differences-from-zx81-basic) and [Numbers](README.md#numbers-full-floating-point-float-islands-or-integer-only), and are only summarised here.

## Reporting a problem

Please open an [issue on GitHub](../../issues) with:

- the BASIC listing (or the `.p` file), and which program and version you used;
- the options you chose, especially the **Numbers** mode, **RAM** and **Output**;
- what happens on a real ZX81 or in the emulator, and what happens with the compiled program.

A short listing that shows the problem is the most useful thing you can send.

## Compiler

### Programs compiled with 0.9.1 that read the screen with PEEK

*Fixed in 0.9.2: recompile.* Programs compiled with 0.9.1 or earlier that read the screen through DF_CC or S_POSN, as in `PEEK (PEEK 16398+256*PEEK 16399)`, read the wrong place, which breaks collision detection in many games. Compile them again with 0.9.2.

### Programs compiled with 0.9.2 or earlier that call machine code

*Changed in 0.9.3: recompile.* `USR` now hands machine code the same registers as ZX81 BASIC (BC the address, A its low byte, HL 1520h, carry clear), and in full floating point returns 0–65535. Programs compiled before 0.9.3 behave as they did; compile them again to get this. Listings with machine code in line 1 compiled with 0.9.2 or earlier lost that code: compile them again with 0.9.3.

### Programs compiled with 0.9.3 or earlier

*Changed in 0.9.4: recompile.* Keyword characters (`CHR$ 245` and the like) now print as their words, `""` in a string is code 192 as on a ZX81, `NEXT` without its `FOR` gives report 1 and a `GOSUB` that never returns gives report 4. Programs compiled before 0.9.4 behave as they did, and the decompiler still checks them against the way they were compiled. Compile them again to get the changes.

### Machine code kept from the listing

- Machine code that reads or changes the BASIC variables, or the program's own lines, through VARS, E_LINE, CH_ADD or PPC won't work, because a compiled program keeps its variables in its own format. The compiler warns about it.
- Machine code reached only through a calculated address (`USR A`) or stored outside a `REM` (for example in a string or array poked at run time) can't be recognised. Put it in a `REM` in line 1, or call it with a fixed address.
- Every line up to the last machine code line is kept as it is (as BASIC, not compiled), because moving any of them would move the machine code. Put machine code lines first.

### Long strings use more memory

With long strings, every string variable takes as much memory as the longest string the program can hold (see the README). A program with many string variables and a long string in quotes may need **Max string length** lowered, or a 32K RAM pack. `VAL` in float islands and integer only reads at most the first 255 characters of a string.

### Changing DF_CC or S_POSN with POKE doesn't move the print position

Compiled programs keep their own print position and copy it into DF_CC and S_POSN before each `PEEK` and `USR`. They don't read it back. So a `POKE` into those system variables, or machine code that prints through the ROM and is called with `USR`, doesn't move the place where the next compiled `PRINT` goes.

**Way round it:** use `PRINT AT` to set the position after the `POKE` or `USR`.

### PRINT AT off the screen is ignored

`PRINT AT` with a column of 32 or more, or a line below 21, is ignored in a compiled program, which prints at the current position instead. A ZX81 stops with an error (report B for a column of 32 or more).

**Way round it:** keep `AT` within lines 0–21 and columns 0–31. Programs that rely on the error to stop won't stop.

### No "variable not found"

Variables in compiled programs start at 0 (numbers) or empty (strings), so a program that uses a variable before setting it carries on, where a ZX81 stops with report 2. This can hide a bug in a listing. For example, a program that prints a string before giving it a value prints nothing when compiled, but stops on a ZX81. `NEXT I` when `I` was never set gives report 1 rather than report 2.

### VAL and INPUT can't use the program's variables

`VAL "2*3+1"` works out the sum as on a ZX81, and so does typing `2*3` at a numeric `INPUT`. But `VAL "X*10"`, or typing `X+1` at `INPUT`, stops with report 2, because the ZX81's ROM, which works out the expression, can't see a compiled program's variables.

**Way round it:** work the value out in BASIC (`LET R=X*10`); use `VAL` only on digits and operators.

### INPUT

- At most 31 characters can be typed.
- `STOP` can't be typed to break out of an `INPUT` (report D on a ZX81).
- A string being typed isn't shown between quote marks.
- In float islands and integer only, a numeric `INPUT` reads a whole number, with an optional sign.

**Way round it:** to let the player stop, check for a special answer (such as `Q`).

### The screen scrolls when it is full

When `PRINT` reaches the bottom of the screen, a compiled program scrolls up and carries on, where a ZX81 stops with report 5 (screen full). Programs that print past the bottom on purpose to stop won't stop.

### Some values aren't range checked

A ZX81 stops with report B (integer out of range) or 3 (subscript wrong) for these; a compiled program carries on:

- `POKE` with a value outside −255 to 255 (the low byte is stored), `PLOT` and `UNPLOT` outside 0–63 and 0–43, `CHR$` over 255, `TAB` with a negative number;
- a string slice past the end of the string (`A$(5)` of a 3-letter string gives an empty string).

**Way round it:** keep values in range; check a string's length with `LEN` before slicing it.

### STR$ followed straight away by a slice

`STR$ N(2 TO 3)` gives a different result from a ZX81.

**Way round it:** put brackets round it, `(STR$ N)(2 TO 3)`, which works the same in both.

### Compiled programs run faster

Compiled programs are about 3 times faster than ZX81 BASIC in full floating point, and 20 times or more in float islands. Games written for the speed of BASIC can become too fast to play.

**Way round it:** add `PAUSE` lines in the main loop, or use full floating point, which is closest to BASIC speed.

### Float islands and integer only behave differently by design

In float islands and integer only modes, variables hold whole numbers from −32768 to 32767, division of whole numbers drops the fraction (`7/2` is 3), and numbers wrap round past 32767. A test such as `IF F/2<>INT (F/2)`, which looks for odd numbers, is never true there. Dividing by 0 gives 0 instead of report 6, `RND` gives different numbers from a ZX81, and a `STEP` that isn't whole is rounded (`STEP -0.25` becomes 0, so the loop never ends). **Full floating point**, the default, behaves like the ZX81. See the README's [plain-English explanation](README.md#what-float-islands-means-in-plain-words).

### DIM sizes must be constant, and arrays aren't bounds checked

`DIM A(N)` with a variable size, and arrays of more than 2 dimensions, can't be compiled (BASIC only output accepts them). Reading or writing past the end of an array isn't checked, so it can damage other variables instead of stopping with report 3.

### STOP shows report 0, not report 9

On a ZX81, `STOP` ends the program with report `9/` and the line number (for example `9/550`). A compiled program ends the same way at a `STOP` as at the end of the program: it returns to BASIC, and the ZX81 shows `0/` with the number of the line holding `RAND USR` (usually `0/10`). Everything the program printed stays on the screen, and nothing else is different.

On a ZX81, typing `CONT` after `STOP` carries on from the next line. That can't be done with a compiled program (see the next item), so `CONT` after a compiled program stops doesn't restart it; use `RUN` or `GOTO 10` to run it again.

### LIST, LLIST and CONT do nothing

A compiled program has no BASIC to list, and nothing stopped to continue, so these are accepted with a warning and ignored.

## Decompiler

- Only programs made by this compiler get their BASIC rebuilt. Other machine code, including the output of other ZX81 compilers, is disassembled, but not turned back into BASIC.
- The BASIC rebuilt from a program made by 0.9.2 or earlier compiles with the fixes in the current version, so it may behave a little differently from the original program (see the first two compiler items above).
- **Explanations** describe what each instruction does, not why: "HL = HL + DE" doesn't say that this finds a line of the screen. The routine summaries are worked out from what a routine uses (ROM routines, system variables, ports, loops, copying), so they are a guide, not a full description. Code reached only through a jump table or the stack has no summary unless a control file marks it as code.
- **Making a control file by running the program** (`--make-ctl`):
  - It needs your own copy of the ZX81 ROM.
  - It only finds code the run reaches. Parts of a game reached only by playing well, or by a particular key, may be missed; run it for longer or give keys with `--keys`.
  - The TV picture isn't made. Programs that draw their own picture (hi-res graphics using the display interrupt) don't run as they would on a ZX81, so less of them is found.
  - Machine code copied somewhere else before it runs (above RAMTOP, say) isn't in the file, so it can't be listed. The control file says how many bytes that was.
  - The ZX Printer, tape and the 50/60 Hz setting aren't there: `SAVE` and `COPY` do nothing, and `LOAD` and `NEW` end the run.
- **Other assemblers:** names you give in a control file go into the `.asm` as they are, so they must be names your assembler accepts (not one of its own keywords).

## .P Toolkit

- Drawing on the Screen tab only works on a full-size (16K-style) display. A collapsed display, as a 1K or 2K ZX81 keeps it, has lines of different lengths, so drawing is refused.

## Windows

- The programs aren't code-signed yet, so Windows SmartScreen may say "Windows protected your PC" the first time one runs. Click **More info → Run anyway**.
- The programs have been tested automatically on Linux with Mono and built on Windows, but have had little use on real Windows PCs, real ZX81s and emulators so far. Reports of anything that doesn't work are very welcome.
