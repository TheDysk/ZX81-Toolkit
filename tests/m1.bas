# Machine code kept in line 1 (V0.9.3): the compiler keeps line 1 exactly where it is
# (its code still at 16514) and puts the compiled program after it. The routines show
# what USR hands them (registers and flags must be as the ROM leaves them), and one
# writes to the screen. run_tests.sh compares it with the ROM's own BASIC.
#   16514 PUSH AF : POP BC : RET          AF on entry (A = low byte, F = 54h)
#   16517 PUSH HL : POP BC : RET          HL on entry (1520h)
#   16520 LD BC,0 : RL C : RET            the carry flag on entry (0)
#   16526 LD HL,(D_FILE) : INC HL : LD (HL),8 : RET   a grey square at the top left
#   16533 DB 4Dh,40h                      data read with PEEK
1 REM \F5\C1\C9\E5\C1\C9\01\00\00\CB\11\C9\2A\0C\40\23\36\08\C9\4D\40
10 PRINT AT 2,0;USR 16514
20 PRINT AT 3,0;USR 16517
30 LET X=7
40 IF X>3 THEN LET Y=1
50 PRINT AT 4,0;USR 16520
60 LET Z=X<9
70 PRINT AT 5,0;USR 16520
80 PRINT AT 15,0;
90 PRINT AT 6,0;USR 16520
100 RAND USR 16526
110 PRINT AT 7,0;PEEK 16533;" ";PEEK 16534
120 LET A=USR 16514
130 PRINT AT 8,0;INT (A/256);" ";A-256*INT (A/256)
