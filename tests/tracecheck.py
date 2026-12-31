#!/usr/bin/env python3
"""tracecheck.py prog.bas ... : run each program, as ZX81 BASIC and compiled (prog.p), in the
Toolkit's own Z80 emulator (Zx81Trace.cs, through V095Test.exe --screen) and in the test
harness (run81.py), and check the screens are the same. The two are written independently,
so this checks the emulator that zx81dc --make-ctl uses. Needs tests/zx81.rom,
/tmp/v095test.exe and /tmp/tooltest.exe (run_tests.sh builds them)."""
import subprocess, sys, os
ROM = 'tests/zx81.rom'
P = ' ??????????"£$:?()><=+-*/;,.0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ'
def norm(rows):   # block graphics and inverse are drawn differently by the two: compare the text
    return [''.join(c if c in P else '?' for c in r).replace('?', ' ').rstrip() for r in rows]
def harness(p, basic):
    out = subprocess.run(['python3', 'tests/run81.py', p, '--rom', ROM, '--frames', '6000'] + (['--basic'] if basic else []),
                         capture_output=True, text=True).stdout.splitlines()
    return norm([l[1:33] for l in out if l.startswith('|') and len(l) >= 34][:22])
def mine(p):
    out = subprocess.run(['mono', '/tmp/v095test.exe', '--screen', ROM, p, '6000'], capture_output=True, text=True).stdout.splitlines()
    return norm([l[1:33] for l in out if l.startswith('|')][:22])
ok = bad = 0
for f in sys.argv[1:]:
    name = os.path.basename(f)
    bp = '/tmp/zx81trace_' + name.replace('.bas', '.p')
    subprocess.run(['mono', '/tmp/tooltest.exe', '--mkp', f, bp], capture_output=True)
    for what, p, basic in (('BASIC', bp, True), ('compiled', f.replace('.bas', '.p'), False)):
        h, m = harness(p, basic), mine(p)
        if h == m: ok += 1
        else:
            bad += 1
            print('DIFFERENT: %s (%s)' % (name, what))
            for i, (x, y) in enumerate(zip(h, m)):
                if x != y: print('   row %d  run81 |%s|\n          trace |%s|' % (i, x, y))
print('trace emulator: %d screens the same as run81.py%s' % (ok, '' if bad == 0 else ', %d DIFFERENT' % bad))
sys.exit(1 if bad else 0)
