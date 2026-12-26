# ZX81 BASIC command coverage

How the ZX81 BASIC Toolkit 0.9.4 handles every keyword of ZX81 BASIC: what the compiler accepts, how it compiles it, and every way a compiled program differs from the ZX81's own BASIC. Known problems are also kept in [KNOWN_ISSUES.md](KNOWN_ISSUES.md), and changes in [VERSION_HISTORY.md](VERSION_HISTORY.md).

## Summary

All 66 ZX81 BASIC keywords are handled. The compiler compiles all of them, the decompiler rebuilds all of them, and BASIC only output passes every one through unchanged.

- **51 behave exactly as on a ZX81.**
- **12 work, with the exceptions listed here.**
- **3 are accepted but do nothing** in a compiled program (`LIST`, `LLIST`, `CONT`).

Most of the remaining exceptions are **error reports a compiled program doesn't give**. A ZX81 stops with a report when a value is out of range; a compiled program carries on, to stay fast and small. They matter only to programs with a bug, or ones that rely on an error to stop. Everything else is in [All exceptions](#all-exceptions).

| Coverage | Count | Keywords |
| --- | --- | --- |
| Same as on a ZX81 | 51 | Statements: `CLEAR` `CLS` `COPY` `FAST` `FOR` `GOSUB` `GOTO` `IF` `LET` `LOAD` `LPRINT` `NEW` `NEXT` `PAUSE` `RAND` `REM` `RETURN` `RUN` `SAVE` `SCROLL` `SLOW`. Functions: `ABS` `ACS` `ASN` `ATN` `CODE` `COS` `EXP` `INKEY$` `INT` `LEN` `LN` `NOT` `PEEK` `PI` `RND` `SGN` `SIN` `SQR` `TAN` `USR`. Operators: `""` `**` `AND` `OR` `<=` `>=` `<>` `THEN` `TO` `STEP` |
| Works, with exceptions | 12 | Statements: `DIM` `INPUT` `PLOT` `POKE` `PRINT` `STOP` `UNPLOT`. Functions: `CHR$` `STR$` `VAL`. Separators: `AT` `TAB` |
| Accepted, does nothing | 3 | `CONT` `LIST` `LLIST` (a compiled program has no BASIC to list and nothing stopped to continue; the compiler gives a warning) |

## How this was checked

- **Keywords:** the list is the ZX81 ROM's own token table. It has 31 statements and 23 functions (including `RND`, `INKEY$` and `PI`). There are also 12 operator and separator keywords: `""`, `AT`, `TAB`, `**`, `OR`, `AND`, `<=`, `>=`, `<>`, `THEN`, `TO` and `STEP`.
- **Source:** each keyword was traced through the compiler's parser, code generator and runtime.
- **Tests on the real ROM:** over 30 test programs cover every keyword, its edge cases and the error reports. Each was compiled in full floating point and in float islands and run on the ZX81 ROM. The screen, printer output and error report were compared with the ROM's own BASIC running the same listing. Every compiled test program was also decompiled and checked to rebuild to identical machine code. The ones that cover the 0.9.4 fixes are kept in the test suite (`tests/f10.bas`, `tests/cs/V094Test.cs`), alongside the existing tests (`tests/run_tests.sh`).
- **Number modes:** everything described here is for **full floating point**, the default. Float islands and integer only differ by design; see [Number modes](#number-modes).

## Statements

All 31 ZX81 statements compile.

| Statement | Forms accepted | How it is compiled | Differences from a ZX81 |
| --- | --- | --- | --- |
| `CLEAR` | `CLEAR` | Sets every variable back to 0 or empty | None (afterwards variables read as 0 rather than giving report 2, as everywhere) |
| `CLS` | `CLS` | Clears the screen | None |
| `CONT` | `CONT` | Accepted with a warning, does nothing | Nothing stopped to continue |
| `COPY` | `COPY` | The ROM's printer routine | None; with no printer the ROM carries on |
| `DIM` | `DIM A(n)`, `DIM A(n,m)`, `DIM A$(n)`, `DIM A$(n,m)` | Memory reserved when compiled; running `DIM` again clears the array, as on a ZX81 | Sizes must be constant numbers, and at most 2 dimensions (numeric, or `A$(n,m)`). Subscripts aren't checked (no report 3). Strings over 255 characters switch on long strings |
| `FAST` | `FAST` | The ROM's routine | None |
| `FOR` | `FOR v=a TO b`, `FOR v=a TO b STEP c` | Single-letter variable, as on a ZX81. A loop that doesn't run skips to its `NEXT`; jumping out of a loop or starting it again works as on a ZX81 | None in full floating point (float islands: see [Number modes](#number-modes)) |
| `GOSUB` | `GOSUB n`, `GOSUB` *expression* (`GOSUB U`, `GOSUB T+50`) | A fixed line is a direct call; a calculated line is looked up in a line table at run time, and a missing line goes to the next one. Each `GOSUB` first checks there's room on the stack | None: a `GOSUB` that never returns stops with report 4, as on a ZX81 (since 0.9.4) |
| `GOTO` | `GOTO n`, `GOTO` *expression*; `GO TO` also accepted | As `GOSUB`; fractions round as on a ZX81 (`GOTO 25.6` goes to 26) | None |
| `IF` | `IF` *condition* `THEN` *statement* (any statement, including another `IF`) | A test and a jump | None. Extension: `IF X THEN 100` is taken as `THEN GOTO 100` (a ZX81 stops with report C) |
| `INPUT` | `INPUT A`, `INPUT A$`, `INPUT A(n)`, `INPUT A$(n)`, `INPUT A$(n TO m)` | Its own input line at the bottom of the screen, with an inverse `L` cursor, `RUBOUT` and `NEWLINE` | Up to 31 characters. A number may be an expression (`2*3`), but not one that names the program's variables (report 2). `STOP` can't be typed to break out (no report D). A string isn't shown between quotes while it's typed. Float islands reads a whole number only |
| `LET` | `LET A=…`, `LET A$=…`, `LET A(n)=…`, `LET A$(n TO m)=…`; `LET` may be left out | Assignment; slices and fixed-length `DIM` strings are padded or cut short as on a ZX81 | None. Extension: `LET` is optional |
| `LIST` | `LIST`, `LIST n` | Accepted with a warning, does nothing | No BASIC to list |
| `LLIST` | `LLIST`, `LLIST n` | Accepted with a warning, does nothing | No BASIC to list |
| `LOAD` | `LOAD "name"`, `LOAD ""` | The ROM's tape routine; the loaded program runs if it auto-runs | None |
| `LPRINT` | As `PRINT`: `;` `,` `AT` `TAB` | The ROM's printer routines; keyword characters through the ROM's own keyword routine | None (since 0.9.4 keyword characters print as their words) |
| `NEW` | `NEW` | The ROM's routine | None |
| `NEXT` | `NEXT v` | Finds the loop by its variable, as on a ZX81 | None: `NEXT` with no `FOR` for that variable stops with report 1 (since 0.9.4). If the variable was never set at all, a ZX81 gives report 2 instead |
| `PAUSE` | `PAUSE n` | Waits for `n` frames or a key | None |
| `PLOT` | `PLOT x,y` | Its own plotting routine | `x` outside 0–63 or `y` outside 0–43 isn't checked (no report B) |
| `POKE` | `POKE addr,value` | Writes the byte; −1 to −255 are stored as 255 to 1, as on a ZX81 | A value outside −255 to 255 isn't checked (no report B); its low byte is stored |
| `PRINT` | Items separated by `;` and `,`; `AT r,c`; `TAB n`; a `;` or `,` at the end; `PRINT` alone | Its own print routine: numbers in the ZX81's format, 16-column `,` zones, `TAB` wrapping past 31, keyword characters as their words with the ROM's spacing. Before `PEEK` and `USR` the print position is copied to DF_CC and S_POSN | `AT` off the screen is ignored (no report B). When the screen is full it scrolls up instead of stopping with report 5. `TAB` with a negative number isn't checked |
| `RAND` | `RAND`, `RAND 0`, `RAND n`, `RAND USR n` | Sets the ZX81's own SEED; `RAND` and `RAND 0` use the frame counter | None |
| `REM` | `REM` *text* | Dropped (a comment), unless it holds machine code: then it and the lines before it are kept exactly | None |
| `RETURN` | `RETURN` | Returns from `GOSUB`, also from inside a `FOR` loop | None (report 7 with no `GOSUB`, as on a ZX81) |
| `RUN` | `RUN`, `RUN n` | Clears the variables and `GOSUB`s, then jumps | None |
| `SAVE` | `SAVE "name"` | The ROM's tape routine, then the program carries on | None (`SAVE ""` gives report F, as on a ZX81) |
| `SCROLL` | `SCROLL` | Scrolls up a line and prints at the start of the bottom line | None |
| `SLOW` | `SLOW` | The ROM's routine | None |
| `STOP` | `STOP` | Returns to BASIC from any depth of `GOSUB` | Shows report `0/10` rather than `9/` and the line number |
| `UNPLOT` | `UNPLOT x,y` | As `PLOT` | As `PLOT` |

## Functions and operators

All 23 functions and all operators compile. In full floating point, 20 of the functions give exactly the ZX81's results, including its rounding and the way it prints numbers. The calculator functions use the ZX81 ROM's own routines, so their results and maths errors are the ZX81's: report 6 for overflow and report A for an invalid argument.

### Functions

| Function | Example | Differences from a ZX81 |
| --- | --- | --- |
| `ABS` `SGN` `INT` | `INT -2.7` is −3 | None |
| `SQR` `LN` `EXP` | `SQR -1` and `LN 0` give report A | None |
| `SIN` `COS` `TAN` `ASN` `ACS` `ATN` | Radians, as on a ZX81 | None |
| `PI` | 3.1415927 | None |
| `RND` | After `RAND 1`, the same numbers as a real ZX81 (the ZX81's formula and SEED) | None in full floating point (float islands gives different numbers) |
| `INKEY$` | `IF INKEY$="8" THEN …` | None |
| `PEEK` | `PEEK 16396`; reading the screen through DF_CC works | None |
| `USR` | `USR 16514`, `RAND USR n`; machine code starts with the ROM's registers and returns 0–65535 | None (machine code that reads the BASIC variables won't work: see [All exceptions](#all-exceptions)) |
| `CODE` | `CODE ""` is 0; `CODE """"` is 192 | None |
| `LEN` | Also long strings; `LEN "\F5"` is 1 | None |
| `NOT` | `NOT 7` is 0, `NOT 1=2` is 1 | None |
| `STR$` | `STR$ 3.5`, `STR$ -7` | Slicing straight after it, `STR$ N(2 TO 3)`, gives a different result. Write `(STR$ N)(2 TO 3)`, which matches |
| `CHR$` | `CHR$ 128` (inverse space), `CHR$ 245` prints ` PRINT `, `CHR$ 118` prints `?` | A code over 255 isn't checked (no report B); its low byte is used |
| `VAL` | `VAL "2*3+1"` is 7; `VAL "1+"` gives report C | It can't read the program's variables: `VAL "X*10"` stops with report 2. Integer only: not allowed (a compile error) |

### Operators

| Operator | Differences from a ZX81 |
| --- | --- |
| `+` `-` `*` `/` and unary minus | None: `10/4*2` is 5, `-3+-2` is −5, `1/0` gives report 6 |
| `**` | None: `-2**2` is −4, `2**3**2` is 64, `(-2)**2` gives report A, as on a ZX81 |
| `=` `<` `>` `<=` `>=` `<>` | None: give 1 or 0, on numbers and on strings (`"AB">"A"` is 1) |
| `AND` `OR` | None: `3 AND 0` is 0, `0 OR 5` is 1, `5 AND 2` is 5; string `AND` works (`"YES" AND 1` is `"YES"`, `"NO" AND 0` is empty) |
| `+` on strings | None (`"A"+"B"`) |
| `""` inside a string | None: a quote mark, stored as code 192 as on a ZX81 (since 0.9.4) |
| `TO` | None: every slice form (see [Strings, arrays and numbers](#strings-arrays-and-numbers)) |
| `THEN`, `STEP` | None |
| `AT`, `TAB` | Values off the screen aren't checked (see `PRINT`) |

Order of operations is the ZX81's. Brackets come first, then functions (`SIN X+1` is `(SIN X)+1`), then `**`. Unary minus comes next, so `-2**2` is −4. Then `*` and `/`, `+` and `-`, comparisons, `NOT`, `AND`, and finally `OR`.

### Keyword characters

On a ZX81 every keyword is also a character code: 64–66 are `RND`, `INKEY$` and `PI`, 192 is `""`, and 193–255 are `AT` to `COPY`. Since 0.9.4 a compiled program treats them as the ZX81 does:

- `PRINT` and `LPRINT` show the word, with the ZX81's spacing. A word that starts with a letter gets a space before it, unless it follows a new line, `AT`, `TAB`, a comma or another keyword's space. A word that ends with a letter, digit or `$` gets a space after it. So `PRINT "A";CHR$ 245;CHR$ 245` shows `A PRINT PRINT `. The test suite compares these cases with the ROM.
- Code 192 prints as a quote mark, and codes 67–127 (`CHR$ 118` included) print as `?`.
- In a listing, `\F5` in a string is one character, as on a ZX81, and `""` is code 192.

## Strings, arrays and numbers

In full floating point, variables, strings, arrays and numbers work as on a ZX81. The one exception is subscripts that are out of range.

| Feature | How it works compiled | Differences from a ZX81 |
| --- | --- | --- |
| Numeric variable names | Any length of letters and digits (`SCORE`, `A1B2`). Spaces are ignored, as on a ZX81: `HIGH SCORE` is `HIGHSCORE` (since 0.9.4) | None. Extension: lower case is accepted |
| String variables | One letter and `$` (`A$`), as on a ZX81 | None |
| Names shared by different kinds | `A`, `A(n)` and `A$` are separate, as on a ZX81; `DIM A$(n)` replaces a simple `A$` | None |
| Unset variables | Start at 0 or empty | A ZX81 stops with report 2; a compiled program carries on, which can hide a bug |
| Slicing | `A$(2)`, `A$(2 TO 3)`, `A$( TO 2)`, `A$(4 TO )`, `A$(3 TO 2)` (empty), slices of literals (`"WORLD"(2 TO 3)`) and of expressions (`(A$+B$)(4 TO 8)`) | A slice past the end isn't checked: it gives an empty or short string where a ZX81 stops with report 3 |
| Assigning to a slice | `LET A$(2 TO 3)="XYZ"` fills the slice and cuts or pads, as on a ZX81 | None |
| `DIM` strings | Fixed length, padded with spaces; `A$(2,3)` is one character | None |
| Numeric arrays | 1 or 2 dimensions, starting at 1 | More than 2 dimensions, or a size that isn't a constant, is a compile error. Subscripts aren't checked |
| Long strings | Over 255 characters switch on long strings for the whole program (up to 4096 with Max string length) | None; each string variable then uses more memory |
| Numbers | Written as `.5`, `1E3`, `1.5E-3`, `3E+2`; printed in the ZX81's format (`0.33333333`, `1E-10`, `123456790`) | None |
| Characters | `\hh` codes, `%A` inverse, block graphics, `""` for a quote, `£` | None |
| Line numbers | 1 to 9999, as on a ZX81 | None. Extension: labels instead of line numbers |

## Number modes

Full floating point, the default, behaves as described in this document. The two faster modes keep whole numbers only, by design:

- **Float islands:**
  - Variables hold whole numbers from −32768 to 32767, and numbers wrap round past 32767. For example, `PEEK 16388+256*PEEK 16389` above 32767 becomes negative.
  - Division drops the fraction (`7/2` is 3), and dividing by 0 gives 0 instead of report 6.
  - `RND` gives different numbers from a ZX81.
  - A `STEP` that isn't whole is rounded, so `STEP -0.25` becomes 0 and the loop never ends.
  - Numeric `INPUT` reads a whole number only.
  - Expressions that need fractions (`SIN`, `VAL`, `RND` on its own) are worked out in floating point, then rounded.
- **Integer only:** as float islands, but anything that needs floating point is a compile error naming the line. That means `SIN` … `PI`, `VAL`, `RND` on its own, and numbers like `2.5`.

See the README's [plain-English explanation](README.md#what-float-islands-means-in-plain-words).

## Commands typed at the keyboard

Every command that can be typed on a ZX81 can also go in a compiled program, and all but three do what they would in a ZX81 program:

- **Work inside a compiled program as on a ZX81:** `RUN`, `GOTO`, `CLEAR`, `NEW`, `SAVE`, `LOAD`, `CLS`, `FAST`, `SLOW`, `COPY`.
- **Accepted with a warning, do nothing:** `LIST`, `LLIST`, `CONT`. The only BASIC in memory is the line holding the machine code and the `RAND USR` line. So there's nothing to list, and a compiled program can't be continued from where it stopped.

When a compiled program has stopped, the ZX81 is back in its ordinary BASIC, and anything typed works as normal on the program's few BASIC lines:

- `RUN` or `GOTO 10` starts the compiled program again.
- `LIST` shows the `REM` and `RAND USR` lines.
- `CONT` doesn't restart it.

`EDIT` and the cursor keys are keys, not keywords, so they don't apply to a listing.

## Error reports

In full floating point, a compiled program gives 8 of the ZX81's error reports: 1, 4, 6, 7, A, C, D and F. The others are checks a compiled program leaves out to stay fast and small, so it carries on instead of stopping.

| Report | ZX81 meaning | In a compiled program |
| --- | --- | --- |
| 0 | OK | Given when the program ends, and also at `STOP` |
| 1 | `NEXT` without `FOR` | Given (since 0.9.4) |
| 2 | Variable not found | Not given: variables start at 0 or empty. Given by `VAL` and numeric `INPUT` when they name a variable |
| 3 | Subscript out of range | Not given for arrays or string slices |
| 4 | Out of memory | Given when `GOSUB`s nest until the stack is full (since 0.9.4). A program too big for the RAM shows `OUT OF MEMORY` when it starts |
| 5 | Screen full | Not given: the screen scrolls up |
| 6 | Arithmetic overflow | Given (`1/0`, `1E38*10`). Float islands: numbers wrap, `1/0` gives 0 |
| 7 | `RETURN` without `GOSUB` | Given |
| 8 | End of file | Doesn't arise (it's for `INPUT` typed as a command) |
| 9 | `STOP` | Not given: `STOP` shows report 0 |
| A | Invalid argument | Given (`SQR -1`, `LN 0`, `(-2)**2`) |
| B | Integer out of range | Not given for `POKE`, `PLOT`, `UNPLOT`, `CHR$`, `TAB` or `PRINT AT` |
| C | Nonsense in BASIC | Given by `VAL` (`VAL "1+"`) |
| D | BREAK | Given when SPACE is pressed (unless BREAK checking is turned off). Not from `INPUT`, where `STOP` can't be typed |
| F | No program name | Given (`SAVE ""`) |

## Decompiler

The decompiler covers every keyword in both kinds of program. Every compiled test program rebuilt to BASIC that compiles back to identical machine code, in both number modes.

- **Ordinary BASIC programs:** every keyword and character is listed, with the same `\hh`, `%A` and block-graphic codes the compiler reads. A line that can't be shown as text, such as machine code in a `REM`, is written as `\hh` codes, so the listing turns back into an identical program.
- **Programs made by the compiler:** every statement, function and operator above is rebuilt as BASIC. That covers all three number modes, long strings, kept machine code lines, `LPRINT`, `COPY`, `SAVE`, `LOAD` and `NEW`. The rebuilt BASIC is compiled again and compared with the file, and the report says whether it is identical. Programs made by earlier versions are checked against the way those versions compiled them.

Some things can't come back, because a compiled program doesn't contain them:

- **Variable names** aren't stored in machine code, so variables are renamed (`A`, `B`, `C` … in the order they're used).
- **Comments:** `REM` lines are dropped when compiling, unless they hold machine code.
- **Line numbers** come back exactly when the program has a calculated `GOTO` or `GOSUB`, because its line table holds them. Otherwise lines are numbered 10, 20, 30 …, with every `GOTO` and `GOSUB` pointing at the right line.
- **Spacing and spelling** (`GO TO` or `GOTO`, a `LET` left out) come back in the ZX81's own form.

## All exceptions

13 differences from a ZX81 remain in full floating point. All of them are also in [KNOWN_ISSUES.md](KNOWN_ISSUES.md).

| # | Exception | Way round it |
| --- | --- | --- |
| 1 | `VAL` and numeric `INPUT` can't use the program's variables (report 2) | Work out the value in BASIC; `VAL` of digits and operators works |
| 2 | `STR$ N(2 TO 3)` without brackets gives a different result | Write `(STR$ N)(2 TO 3)` |
| 3 | `INPUT`: up to 31 characters; `STOP` can't be typed; a string isn't shown in quotes | Check for a special answer (such as `Q`) to stop |
| 4 | The screen scrolls when full instead of report 5 | None needed; programs that stop at a full screen carry on |
| 5 | String slices past the end aren't checked (no report 3) | Check the length with `LEN` first |
| 6 | Values out of range for `POKE`, `PLOT`, `UNPLOT`, `CHR$` and `TAB` aren't checked (no report B) | Keep values in range |
| 7 | Machine code that reads the BASIC variables (VARS, E_LINE, CH_ADD, PPC) doesn't work; the compiler warns | Pass values with `POKE` and `PEEK` instead |
| 8 | `STOP` shows report `0/10`, not `9/` and the line number | None needed |
| 9 | `PRINT AT` off the screen is ignored (no report B) | Keep `AT` within 0–21 and 0–31 |
| 10 | No "variable not found": variables start at 0 or empty (and `NEXT` on a variable never set gives report 1, not 2) | Set variables before using them |
| 11 | `DIM` sizes must be constant, with at most 2 dimensions; array subscripts aren't checked | Use a constant size; split a 3-dimensional array |
| 12 | `LIST`, `LLIST` and `CONT` do nothing | None needed |
| 13 | Changing DF_CC or S_POSN with `POKE` doesn't move the print position | Use `PRINT AT` |

Float islands and integer only add the by-design differences under [Number modes](#number-modes). Compiled programs also run 3 to 20 times faster than BASIC, which can make games too fast; KNOWN_ISSUES.md covers that too.

These were fixed in 0.9.4 after this check, and now behave as on a ZX81:

- spaces in variable names;
- keyword characters printing as their words, and `""` stored as code 192;
- `NEXT` without `FOR` (report 1);
- a `GOSUB` that never returns (report 4).

The compiler also accepts a few things a ZX81 doesn't: `LET` left out, `IF X THEN 100` without `GOTO`, lower-case keywords and names, and labels instead of line numbers.
