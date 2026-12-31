#!/usr/bin/env python3
"""assemblers.py tool file.asm file.p : assemble a decompiler listing with pasmo, sjasmplus
or z88dk-z80asm and check that every block gives the same bytes as the .p file.
pasmo writes one binary (gaps filled); the sjasmplus and z88dk listings write one file per
block (name_XXXX.bin / name_code_XXXX.bin), found by the address in their names."""
import sys, subprocess, re, os, tempfile, glob, shutil
tool, asm, pf = sys.argv[1:4]
tools = {'pasmo': os.environ.get('PASMO', 'pasmo'), 'sjasmplus': os.environ.get('SJASMPLUS', 'sjasmplus'),
         'z88dk': os.environ.get('Z88DK_Z80ASM', 'z88dk-z80asm')}
p = open(pf, 'rb').read()
mem = bytearray(65536); mem[0x4009:0x4009 + len(p)] = p
src = open(asm).read()
blocks = []
for line in src.splitlines():
    m = re.match(r'\s+ORG\s+([0-9A-Fa-f]+)h', line)
    if m: blocks.append([int(m.group(1), 16), None]); continue
    if not blocks or line.lstrip().startswith(';') or ';' not in line: continue
    code, comment = line.split(';', 1)
    m = re.match(r'\s([0-9A-F]{4})\b(.*)$', comment)
    if not m or not code.strip(): continue
    a = int(m.group(1), 16)
    if code.strip().upper().startswith('DB '): n = len(code.strip()[3:].split(','))
    else: n = len(re.match(r'\s*((?:[0-9A-F]{2} )*[0-9A-F]{2})', m.group(2)).group(1).split())
    blocks[-1][1] = max(blocks[-1][1] or 0, a + n)
d = tempfile.mkdtemp()
stem = os.path.splitext(os.path.basename(asm))[0]
shutil.copy(asm, os.path.join(d, stem + '.asm'))
if tool == 'pasmo': cmd = [tools[tool], '--bin', stem + '.asm', stem + '.bin']
elif tool == 'sjasmplus': cmd = [tools[tool], '--nologo', stem + '.asm']
else: cmd = [tools[tool], '-b', '-o' + stem + '.bin', stem + '.asm']
r = subprocess.run(cmd, capture_output=True, text=True, cwd=d)
if r.returncode != 0:
    print('%s: ASSEMBLY FAILED\n%s%s' % (tool, r.stdout[-1500:], r.stderr[-1500:])); sys.exit(1)
got = {}
if tool == 'pasmo':
    b = open(os.path.join(d, stem + '.bin'), 'rb').read(); base = blocks[0][0]
    for i, x in enumerate(b): got[base + i] = x
else:
    for f in glob.glob(os.path.join(d, '*.bin')):
        m = re.search(r'_([0-9A-F]{4})\.bin$', f)
        if not m: continue
        base = int(m.group(1), 16)
        for i, x in enumerate(open(f, 'rb').read()): got[base + i] = x
bad = total = 0
for s, e in blocks:
    for a in range(s, e):
        total += 1
        if got.get(a) != mem[a]:
            if bad < 5: print('  %04X: assembled %s, file %02X' % (a, '--' if a not in got else '%02X' % got[a], mem[a]))
            bad += 1
print('%s: %d blocks, %d bytes, %s' % (tool, len(blocks), total, 'identical' if bad == 0 else '%d DIFFERENT' % bad))
sys.exit(1 if bad else 0)
