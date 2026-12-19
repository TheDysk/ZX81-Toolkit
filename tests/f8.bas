# INKEY$ stored in a variable (LET K$=INKEY$), and tested later, as Dino Jump does.
# run_tests.sh presses J and compares it with the ROM's own BASIC.
10 LET N=0
20 FOR I=1 TO 60
30 LET K$=INKEY$
40 IF K$<>"" THEN LET N=N+1
50 IF K$<>"" THEN PRINT AT 0,0;K$;" ";CODE K$;" ";LEN K$
60 NEXT I
70 PRINT AT 1,0;"PRESSED:";N>0
