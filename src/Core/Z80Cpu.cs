// =====================================================================================
//  Z80Cpu.cs - a Z80 processor emulator (V0.9.5), used to run ZX81 programs to find
//  which bytes are code (Zx81Trace.cs)
// -------------------------------------------------------------------------------------
//  The complete instruction set, documented and undocumented (IXH/IXL, SLL, the DDCB
//  forms that copy their result into a register, the ED mirrors), with the flags as a
//  real Z80 sets them, including the copies of result bits 3 and 5. Instructions are
//  decoded with the same x/y/z/p/q split as the disassembler (Z80Disasm.cs).
//
//  Memory and ports go through virtual methods (Read, Write, Fetch, In, Out) so the
//  machine (Zx81Trace) can watch every access. T-states are counted roughly (4 for each
//  opcode fetch, 3 for each other memory access, 4 for each port access, plus the
//  extra time of the slower instructions), which is close enough to time frames.
//  Interrupts are not taken: the ZX81's display isn't emulated, so HALT just sets
//  Halted and carries on (the machine ends the frame there).
// =====================================================================================
namespace ZX81Compiler
{
    public class Z80Cpu
    {
        public readonly byte[] Mem = new byte[0x10000];
        public int A, F, B, C, D, E, H, L;           // 8-bit registers (0-255)
        public int A2, F2, B2, C2, D2, E2, H2, L2;   // the spare set (EX AF,AF' and EXX)
        public int IX, IY, SP, PC, I, R;
        public bool IFF1, IFF2, Halted;
        public int IM;
        public long TStates;
        /// <summary>Address of the instruction being run (its first byte, prefixes included).</summary>
        public int InstrPC;

        const int FS = 0x80, FZ = 0x40, FY = 0x20, FH = 0x10, FX = 0x08, FP = 0x04, FN = 0x02, FC = 0x01;
        static readonly int[] SZ = new int[256], SZP = new int[256];

        static Z80Cpu()
        {
            for (int i = 0; i < 256; i++)
            {
                int f = (i & 0x80) | (i & (FY | FX)) | (i == 0 ? FZ : 0);
                SZ[i] = f;
                int bits = 0;
                for (int k = 0; k < 8; k++) if ((i & (1 << k)) != 0) bits++;
                SZP[i] = f | ((bits & 1) == 0 ? FP : 0);
            }
        }

        // ---- memory and ports (the machine overrides these)
        public virtual int Read(int a) { TStates += 3; return Mem[a & 0xFFFF]; }
        public virtual void Write(int a, int v) { TStates += 3; Mem[a & 0xFFFF] = (byte)v; }
        /// <summary>A byte at PC (opcode or operand). m1: an opcode fetch.</summary>
        public virtual int Fetch(bool m1)
        {
            TStates += m1 ? 4 : 3;
            if (m1) R = (R & 0x80) | ((R + 1) & 0x7F);
            int v = Mem[PC];
            PC = (PC + 1) & 0xFFFF;
            return v;
        }
        public virtual int In(int port) { return 0xFF; }
        public virtual void Out(int port, int v) { }

        int Fetch16() { int lo = Fetch(false); return lo | Fetch(false) << 8; }
        int Read16(int a) { int lo = Read(a); return lo | Read((a + 1) & 0xFFFF) << 8; }
        void Write16(int a, int v) { Write(a, v & 0xFF); Write((a + 1) & 0xFFFF, (v >> 8) & 0xFF); }
        void Push(int v) { SP = (SP - 1) & 0xFFFF; Write(SP, (v >> 8) & 0xFF); SP = (SP - 1) & 0xFFFF; Write(SP, v & 0xFF); TStates += 1; }
        int Pop() { int v = Read16(SP); SP = (SP + 2) & 0xFFFF; return v; }

        public int BC { get { return B << 8 | C; } set { B = (value >> 8) & 0xFF; C = value & 0xFF; } }
        public int DE { get { return D << 8 | E; } set { D = (value >> 8) & 0xFF; E = value & 0xFF; } }
        public int HL { get { return H << 8 | L; } set { H = (value >> 8) & 0xFF; L = value & 0xFF; } }
        public int AF { get { return A << 8 | F; } set { A = (value >> 8) & 0xFF; F = value & 0xFF; } }

        // ---- the index mode of the instruction being run: 0 = HL, 1 = IX, 2 = IY
        int ix;
        int Idx { get { return ix == 0 ? HL : ix == 1 ? IX : IY; } set { if (ix == 0) HL = value; else if (ix == 1) IX = value & 0xFFFF; else IY = value & 0xFFFF; } }
        int IdxAddr(int d) { return ((ix == 1 ? IX : IY) + (sbyte)(byte)d) & 0xFFFF; }

        /// <summary>Register r (B C D E H L (HL) A = 0-7). In index mode H, L are IXH, IXL
        /// unless the other operand is (IX+d) (plainHL); 6 is the memory operand at addr.</summary>
        int GetR(int r, int addr, bool plainHL)
        {
            switch (r)
            {
                case 0: return B; case 1: return C; case 2: return D; case 3: return E;
                case 4: return (ix == 0 || plainHL) ? H : ix == 1 ? IX >> 8 : IY >> 8;
                case 5: return (ix == 0 || plainHL) ? L : ix == 1 ? IX & 0xFF : IY & 0xFF;
                case 6: return Read(addr);
                default: return A;
            }
        }

        void SetR(int r, int v, int addr, bool plainHL)
        {
            v &= 0xFF;
            switch (r)
            {
                case 0: B = v; break; case 1: C = v; break; case 2: D = v; break; case 3: E = v; break;
                case 4: if (ix == 0 || plainHL) H = v; else if (ix == 1) IX = (IX & 0xFF) | v << 8; else IY = (IY & 0xFF) | v << 8; break;
                case 5: if (ix == 0 || plainHL) L = v; else if (ix == 1) IX = (IX & 0xFF00) | v; else IY = (IY & 0xFF00) | v; break;
                case 6: Write(addr, v); break;
                default: A = v; break;
            }
        }

        /// <summary>Address of the (HL) / (IX+d) operand; reads d in index mode.</summary>
        int MemOperand() { if (ix == 0) return HL; TStates += 5; return IdxAddr(Fetch(false)); }

        int GetRP(int p) { switch (p) { case 0: return BC; case 1: return DE; case 2: return Idx; default: return SP; } }
        void SetRP(int p, int v) { v &= 0xFFFF; switch (p) { case 0: BC = v; break; case 1: DE = v; break; case 2: Idx = v; break; default: SP = v; break; } }
        int GetRP2(int p) { return p == 3 ? AF : GetRP(p); }
        void SetRP2(int p, int v) { if (p == 3) AF = v & 0xFFFF; else SetRP(p, v); }

        bool Cond(int y)
        {
            switch (y)
            {
                case 0: return (F & FZ) == 0; case 1: return (F & FZ) != 0;
                case 2: return (F & FC) == 0; case 3: return (F & FC) != 0;
                case 4: return (F & FP) == 0; case 5: return (F & FP) != 0;
                case 6: return (F & FS) == 0; default: return (F & FS) != 0;
            }
        }

        // ------------------------------------------------------------------
        //  Arithmetic and logic
        // ------------------------------------------------------------------
        void Add8(int v, int carry)
        {
            int r = A + v + carry;
            F = SZ[r & 0xFF] | ((A ^ v ^ r) & FH) | (((A ^ ~v) & (A ^ r) & 0x80) != 0 ? FP : 0) | (r > 0xFF ? FC : 0);
            A = r & 0xFF;
        }

        int Sub8(int v, int carry, bool store)
        {
            int r = A - v - carry;
            int f = SZ[r & 0xFF] | FN | ((A ^ v ^ r) & FH) | (((A ^ v) & (A ^ r) & 0x80) != 0 ? FP : 0) | (r < 0 ? FC : 0);
            if (store) { F = f; A = r & 0xFF; }
            else F = (f & ~(FY | FX)) | (v & (FY | FX));   // CP: bits 3, 5 come from the operand
            return r & 0xFF;
        }

        void Alu(int op, int v)
        {
            switch (op)
            {
                case 0: Add8(v, 0); break;
                case 1: Add8(v, F & FC); break;
                case 2: Sub8(v, 0, true); break;
                case 3: Sub8(v, F & FC, true); break;
                case 4: A &= v; F = SZP[A] | FH; break;
                case 5: A ^= v; F = SZP[A]; break;
                case 6: A |= v; F = SZP[A]; break;
                default: Sub8(v, 0, false); break;
            }
        }

        int Inc8(int v)
        {
            int r = (v + 1) & 0xFF;
            F = (F & FC) | SZ[r] | (r == 0x80 ? FP : 0) | ((r & 0x0F) == 0 ? FH : 0);
            return r;
        }

        int Dec8(int v)
        {
            int r = (v - 1) & 0xFF;
            F = (F & FC) | SZ[r] | FN | (r == 0x7F ? FP : 0) | ((r & 0x0F) == 0x0F ? FH : 0);
            return r;
        }

        int Add16(int a, int b)
        {
            int r = a + b;
            F = (F & (FS | FZ | FP)) | (((a ^ b ^ r) >> 8) & FH) | ((r >> 8) & (FY | FX)) | (r > 0xFFFF ? FC : 0);
            TStates += 7;
            return r & 0xFFFF;
        }

        int Adc16(int a, int b)
        {
            int c = F & FC;
            int r = a + b + c;
            F = ((r >> 8) & (FS | FY | FX)) | ((r & 0xFFFF) == 0 ? FZ : 0) | (((a ^ b ^ r) >> 8) & FH) |
                (((a ^ ~b) & (a ^ r) & 0x8000) != 0 ? FP : 0) | (r > 0xFFFF ? FC : 0);
            TStates += 7;
            return r & 0xFFFF;
        }

        int Sbc16(int a, int b)
        {
            int c = F & FC;
            int r = a - b - c;
            F = ((r >> 8) & (FS | FY | FX)) | ((r & 0xFFFF) == 0 ? FZ : 0) | (((a ^ b ^ r) >> 8) & FH) | FN |
                (((a ^ b) & (a ^ r) & 0x8000) != 0 ? FP : 0) | (r < 0 ? FC : 0);
            TStates += 7;
            return r & 0xFFFF;
        }

        int Rot(int op, int v)
        {
            int c, r;
            switch (op)
            {
                case 0: c = v >> 7; r = (v << 1 | c) & 0xFF; break;                  // RLC
                case 1: c = v & 1; r = (v >> 1 | c << 7) & 0xFF; break;              // RRC
                case 2: c = v >> 7; r = (v << 1 | (F & FC)) & 0xFF; break;           // RL
                case 3: c = v & 1; r = (v >> 1 | (F & FC) << 7) & 0xFF; break;       // RR
                case 4: c = v >> 7; r = (v << 1) & 0xFF; break;                      // SLA
                case 5: c = v & 1; r = (v >> 1 | (v & 0x80)) & 0xFF; break;          // SRA
                case 6: c = v >> 7; r = (v << 1 | 1) & 0xFF; break;                  // SLL (undocumented)
                default: c = v & 1; r = v >> 1; break;                               // SRL
            }
            F = SZP[r] | c;
            return r;
        }

        void Daa()
        {
            int a = A, corr = 0, carry = F & FC;
            if ((F & FH) != 0 || (a & 0x0F) > 9) corr |= 0x06;
            if (carry != 0 || a > 0x99) { corr |= 0x60; carry = FC; }
            int r;
            int h;
            if ((F & FN) != 0) { h = ((F & FH) != 0 && (a & 0x0F) < 6) ? FH : 0; r = (a - corr) & 0xFF; }
            else { h = (a & 0x0F) > 9 ? FH : 0; r = (a + corr) & 0xFF; }
            F = SZP[r] | h | (F & FN) | carry;
            A = r;
        }

        // ------------------------------------------------------------------
        //  Run one instruction. Returns the T-states it took.
        // ------------------------------------------------------------------
        public int Step()
        {
            long t0 = TStates;
            InstrPC = PC;
            ix = 0;
            int op = Fetch(true);
            while (op == 0xDD || op == 0xFD)
            {
                ix = op == 0xDD ? 1 : 2;
                op = Fetch(true);
            }
            if (op == 0xCB) { if (ix == 0) ExecCB(); else ExecIndexCB(); }
            else if (op == 0xED) { ix = 0; ExecED(); }
            else Exec(op);
            return (int)(TStates - t0);
        }

        void Exec(int op)
        {
            int x = op >> 6, y = (op >> 3) & 7, z = op & 7, p = y >> 1, q = y & 1;
            switch (x)
            {
                case 0:
                    switch (z)
                    {
                        case 0:
                            if (y == 0) { }                                                   // NOP
                            else if (y == 1) { int t; t = A; A = A2; A2 = t; t = F; F = F2; F2 = t; }   // EX AF,AF'
                            else
                            {
                                int d = (sbyte)(byte)Fetch(false);
                                bool jump = y == 3 || (y == 2 ? ((B = (B - 1) & 0xFF) != 0) : Cond(y - 4));
                                if (y == 2) TStates += 1;
                                if (jump) { PC = (PC + d) & 0xFFFF; TStates += 5; }
                            }
                            break;
                        case 1:
                            if (q == 0) SetRP(p, Fetch16());
                            else Idx = Add16(Idx, GetRP(p));
                            break;
                        case 2:
                            switch (y)
                            {
                                case 0: Write(BC, A); break;
                                case 1: A = Read(BC); break;
                                case 2: Write(DE, A); break;
                                case 3: A = Read(DE); break;
                                case 4: Write16(Fetch16(), Idx); break;
                                case 5: Idx = Read16(Fetch16()); break;
                                case 6: Write(Fetch16(), A); break;
                                default: A = Read(Fetch16()); break;
                            }
                            break;
                        case 3: SetRP(p, GetRP(p) + (q == 0 ? 1 : -1)); TStates += 2; break;
                        case 4:
                        case 5:
                        {
                            int addr = y == 6 ? MemOperand() : 0;
                            int v = GetR(y, addr, false);
                            SetR(y, z == 4 ? Inc8(v) : Dec8(v), addr, false);
                            if (y == 6) TStates += 1;
                            break;
                        }
                        case 6:
                        {
                            int addr = y == 6 ? MemOperand() : 0;
                            SetR(y, Fetch(false), addr, false);
                            break;
                        }
                        default:
                            switch (y)
                            {
                                case 0: { int c = A >> 7; A = (A << 1 | c) & 0xFF; F = (F & (FS | FZ | FP)) | (A & (FY | FX)) | c; break; }
                                case 1: { int c = A & 1; A = (A >> 1 | c << 7) & 0xFF; F = (F & (FS | FZ | FP)) | (A & (FY | FX)) | c; break; }
                                case 2: { int c = A >> 7; A = (A << 1 | (F & FC)) & 0xFF; F = (F & (FS | FZ | FP)) | (A & (FY | FX)) | c; break; }
                                case 3: { int c = A & 1; A = (A >> 1 | (F & FC) << 7) & 0xFF; F = (F & (FS | FZ | FP)) | (A & (FY | FX)) | c; break; }
                                case 4: Daa(); break;
                                case 5: A ^= 0xFF; F = (F & (FS | FZ | FP | FC)) | FH | FN | (A & (FY | FX)); break;
                                case 6: F = (F & (FS | FZ | FP)) | (A & (FY | FX)) | FC; break;
                                default: F = ((F & (FS | FZ | FP | FC)) | ((F & FC) != 0 ? FH : 0) | (A & (FY | FX))) ^ FC; break;
                            }
                            break;
                    }
                    break;
                case 1:
                    if (op == 0x76) { Halted = true; break; }
                    {
                        // LD r,r': with (IX+d) on one side, the other side is plain H / L
                        bool mem = y == 6 || z == 6;
                        int addr = mem ? MemOperand() : 0;
                        SetR(y, GetR(z, addr, mem), addr, mem);
                    }
                    break;
                case 2:
                {
                    int addr = z == 6 ? MemOperand() : 0;
                    Alu(y, GetR(z, addr, false));
                    break;
                }
                default:
                    switch (z)
                    {
                        case 0: TStates += 1; if (Cond(y)) PC = Pop(); break;
                        case 1:
                            if (q == 0) SetRP2(p, Pop());
                            else switch (p)
                            {
                                case 0: PC = Pop(); break;
                                case 1:
                                {
                                    int t;
                                    t = B; B = B2; B2 = t; t = C; C = C2; C2 = t; t = D; D = D2; D2 = t;
                                    t = E; E = E2; E2 = t; t = H; H = H2; H2 = t; t = L; L = L2; L2 = t;
                                    break;
                                }
                                case 2: PC = Idx; break;
                                default: SP = Idx; TStates += 2; break;
                            }
                            break;
                        case 2: { int nn = Fetch16(); if (Cond(y)) PC = nn; break; }
                        case 3:
                            switch (y)
                            {
                                case 0: PC = Fetch16(); break;
                                case 2: { int n = Fetch(false); TStates += 4; Out(n | A << 8, A); break; }
                                case 3: { int n = Fetch(false); TStates += 4; A = In(n | A << 8) & 0xFF; break; }
                                case 4:
                                {
                                    int v = Read16(SP); Write16(SP, Idx); Idx = v; TStates += 3; break;
                                }
                                case 5: { int t = DE; DE = HL; HL = t; break; }                // (always HL)
                                case 6: IFF1 = IFF2 = false; break;
                                case 7: IFF1 = IFF2 = true; break;
                            }
                            break;
                        case 4: { int nn = Fetch16(); if (Cond(y)) { Push(PC); PC = nn; } break; }
                        case 5:
                            if (q == 0) { TStates += 1; Push(GetRP2(p)); }
                            else { int nn = Fetch16(); Push(PC); PC = nn; }              // CALL nn (p = 0; the prefixes were taken in Step)
                            break;
                        case 6: Alu(y, Fetch(false)); break;
                        default: TStates += 1; Push(PC); PC = y * 8; break;
                    }
                    break;
            }
        }

        void ExecCB()
        {
            int op = Fetch(true);
            int x = op >> 6, y = (op >> 3) & 7, z = op & 7;
            int addr = HL;
            int v = GetR(z, addr, true);
            switch (x)
            {
                case 0: SetR(z, Rot(y, v), addr, true); if (z == 6) TStates += 1; break;
                case 1:
                {
                    int r = v & (1 << y);
                    F = (F & FC) | FH | (r == 0 ? FZ | FP : 0) | (r & FS) | ((z == 6 ? H : v) & (FY | FX));
                    if (z == 6) TStates += 1;
                    break;
                }
                case 2: SetR(z, v & ~(1 << y), addr, true); if (z == 6) TStates += 1; break;
                default: SetR(z, v | (1 << y), addr, true); if (z == 6) TStates += 1; break;
            }
        }

        /// <summary>DD CB d op / FD CB d op: on (IX+d); the result is also copied into
        /// register z when z isn't 6 (undocumented).</summary>
        void ExecIndexCB()
        {
            int addr = IdxAddr(Fetch(false));
            int op = Fetch(false);
            TStates += 2;
            int x = op >> 6, y = (op >> 3) & 7, z = op & 7;
            int v = Read(addr), r;
            switch (x)
            {
                case 0: r = Rot(y, v); break;
                case 1:
                {
                    int b = v & (1 << y);
                    F = (F & FC) | FH | (b == 0 ? FZ | FP : 0) | (b & FS) | ((addr >> 8) & (FY | FX));
                    return;
                }
                case 2: r = v & ~(1 << y); break;
                default: r = v | (1 << y); break;
            }
            Write(addr, r);
            if (z != 6) { int save = ix; ix = 0; SetR(z, r, 0, true); ix = save; }
        }

        void ExecED()
        {
            int op = Fetch(true);
            int x = op >> 6, y = (op >> 3) & 7, z = op & 7, p = y >> 1, q = y & 1;
            if (x == 1)
            {
                switch (z)
                {
                    case 0:
                    {
                        int v = In(BC) & 0xFF;
                        TStates += 4;
                        F = (F & FC) | SZP[v];
                        if (y != 6) SetR(y, v, 0, true);
                        break;
                    }
                    case 1: TStates += 4; Out(BC, y == 6 ? 0 : GetR(y, 0, true)); break;
                    case 2: HL = q == 0 ? Sbc16(HL, GetRP(p)) : Adc16(HL, GetRP(p)); break;
                    case 3:
                    {
                        int nn = Fetch16();
                        if (q == 0) Write16(nn, GetRP(p)); else SetRP(p, Read16(nn));
                        break;
                    }
                    case 4: { int a = A; A = 0; Sub8(a, 0, true); break; }   // NEG
                    case 5: PC = Pop(); IFF1 = IFF2; break;                  // RETN / RETI
                    case 6: IM = new[] { 0, 0, 1, 2, 0, 0, 1, 2 }[y]; break;
                    default:
                        switch (y)
                        {
                            case 0: I = A; TStates += 1; break;
                            case 1: R = A; TStates += 1; break;
                            case 2: A = I; F = (F & FC) | SZ[A] | (IFF2 ? FP : 0); TStates += 1; break;
                            case 3: A = R; F = (F & FC) | SZ[A] | (IFF2 ? FP : 0); TStates += 1; break;
                            case 4:
                            {
                                int m = Read(HL);
                                Write(HL, ((A << 4) | (m >> 4)) & 0xFF);
                                A = (A & 0xF0) | (m & 0x0F);
                                F = (F & FC) | SZP[A]; TStates += 4; break;
                            }
                            case 5:
                            {
                                int m = Read(HL);
                                Write(HL, ((m << 4) | (A & 0x0F)) & 0xFF);
                                A = (A & 0xF0) | (m >> 4);
                                F = (F & FC) | SZP[A]; TStates += 4; break;
                            }
                        }
                        break;
                }
                return;
            }
            if (x == 2 && z <= 3 && y >= 4) { Block(y, z); return; }
            // every other ED code does nothing (an 8 T-state NOP)
        }

        void Block(int y, int z)
        {
            int dir = (y & 1) == 0 ? 1 : -1;
            bool repeat = y >= 6;
            switch (z)
            {
                case 0:   // LDI LDD LDIR LDDR
                {
                    int v = Read(HL);
                    Write(DE, v);
                    HL = (HL + dir) & 0xFFFF; DE = (DE + dir) & 0xFFFF; BC = (BC - 1) & 0xFFFF;
                    int n = v + A;
                    F = (F & (FS | FZ | FC)) | (BC != 0 ? FP : 0) | (n & FX) | ((n << 4) & FY);
                    TStates += 2;
                    if (repeat && BC != 0) { PC = (PC - 2) & 0xFFFF; TStates += 5; }
                    break;
                }
                case 1:   // CPI CPD CPIR CPDR
                {
                    int v = Read(HL);
                    int r = (A - v) & 0xFF;
                    int h = ((A ^ v ^ r) & FH);
                    HL = (HL + dir) & 0xFFFF; BC = (BC - 1) & 0xFFFF;
                    int n = r - (h != 0 ? 1 : 0);
                    F = (F & FC) | FN | (SZ[r] & (FS | FZ)) | h | (BC != 0 ? FP : 0) | (n & FX) | ((n << 4) & FY);
                    TStates += 5;
                    if (repeat && BC != 0 && r != 0) { PC = (PC - 2) & 0xFFFF; TStates += 5; }
                    break;
                }
                case 2:   // INI IND INIR INDR
                {
                    int v = In(BC) & 0xFF;
                    Write(HL, v);
                    HL = (HL + dir) & 0xFFFF; B = (B - 1) & 0xFF;
                    F = SZ[B] | FN | (F & FC);
                    TStates += 5;
                    if (repeat && B != 0) { PC = (PC - 2) & 0xFFFF; TStates += 5; }
                    break;
                }
                default:  // OUTI OUTD OTIR OTDR
                {
                    int v = Read(HL);
                    B = (B - 1) & 0xFF;
                    Out(BC, v);
                    HL = (HL + dir) & 0xFFFF;
                    F = SZ[B] | FN | (F & FC);
                    TStates += 5;
                    if (repeat && B != 0) { PC = (PC - 2) & 0xFFFF; TStates += 5; }
                    break;
                }
            }
        }
    }
}
