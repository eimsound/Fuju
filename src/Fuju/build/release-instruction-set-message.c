/*
 * Linked into win-x64 windowed (WinExe) Release executables whose instruction-set baseline is x86-64-v3 or
 * x86-64-v4, by Fuju.ReleaseOptimisation.props. Compiled with the cl.exe that Native AOT already uses, with
 * no headers and no CRT dependency.
 *
 * Without it, a windowed program on a processor that lacks the baseline exits with 0xC0000602 and shows
 * nothing: the Native AOT runtime checks the processor in RhInitialize (called from the bootstrapper's wmain,
 * before any managed code) and fails fast, and its message goes to a stderr that a windowed program does not
 * have. This function runs earlier, as a C initializer of the CRT (.CRT$XCU, called before wmain), and shows
 * that message in a message box. It then returns, and the runtime fails fast exactly as before.
 *
 * The test is the one of the runtime (src/native/minipal/cpufeatures.c, minipal_getcpufeatures, .NET 11.0.0)
 * or a part of it, never more: whenever this passes, so does the runtime's check, so a processor the runtime
 * accepts never sees the message. (The runtime also asks GetEnabledXStateFeatures for the AVX state; XGETBV
 * alone is the weaker test.)
 *
 * FUJU_X64_V4 adds the AVX-512 part (x86-64-v4).
 */

void __cpuid(int info[4], int leaf);
void __cpuidex(int info[4], int leaf, int subleaf);
unsigned __int64 _xgetbv(unsigned int xcr);
#pragma intrinsic(__cpuid, __cpuidex, _xgetbv)

__declspec(dllimport) int __stdcall MessageBoxW(void *owner, const unsigned short *text, const unsigned short *caption, unsigned int type);
__declspec(dllimport) void *__stdcall GetProcessWindowStation(void);
__declspec(dllimport) int __stdcall GetUserObjectInformationW(void *object, int index, void *info, unsigned long length, unsigned long *needed);

#define BIT(r, n) (((unsigned)(r) >> (n)) & 1u)

static int HasBaseline(void)
{
    int r[4]; /* eax, ebx, ecx, edx */
    int maxLeaf, maxExtended;
    unsigned __int64 xcr0;

    __cpuid(r, 0);
    maxLeaf = r[0];
    __cpuid(r, 1);
    /* x86-64-v2 (the runtime's own minimum, which it reports separately) is not tested here. */
    /* OSXSAVE, AVX, F16C, FMA, MOVBE */
    if (!(BIT(r[2], 27) && BIT(r[2], 28) && BIT(r[2], 29) && BIT(r[2], 12) && BIT(r[2], 22)))
        return 0;
    xcr0 = _xgetbv(0);
    if ((xcr0 & 0x06) != 0x06) /* the operating system saves XMM and YMM state */
        return 0;
    __cpuid(r, 0x80000000);
    maxExtended = r[0];
    if ((unsigned)maxExtended < 0x80000001u)
        return 0;
    __cpuid(r, 0x80000001);
    if (!BIT(r[2], 5)) /* LZCNT */
        return 0;
    if (maxLeaf < 7)
        return 0;
    __cpuidex(r, 7, 0);
    /* AVX2, BMI1, BMI2 */
    if (!(BIT(r[1], 5) && BIT(r[1], 3) && BIT(r[1], 8)))
        return 0;
#ifdef FUJU_X64_V4
    /* AVX512F, AVX512BW, AVX512CD, AVX512DQ, AVX512VL; the operating system saves opmask and ZMM state */
    if (!(BIT(r[1], 16) && BIT(r[1], 30) && BIT(r[1], 28) && BIT(r[1], 17) && BIT(r[1], 31)))
        return 0;
    if ((xcr0 & 0xE6) != 0xE6)
        return 0;
#endif
    return 1;
}

/* Whether a message box would be seen: not in a service, a scheduled task without a desktop or an SSH session,
   where it would block forever on an invisible window station (what Environment.UserInteractive tests). */
static int IsInteractive(void)
{
    struct { int inherit; int reserved; unsigned long flags; } info; /* USEROBJECTFLAGS */
    unsigned long needed;
    void *station = GetProcessWindowStation();
    if (station == 0 || !GetUserObjectInformationW(station, 1 /* UOI_FLAGS */, &info, sizeof info, &needed))
        return 0;
    return (info.flags & 1 /* WSF_VISIBLE */) != 0;
}

static void __cdecl FujuCheckInstructionSet(void)
{
    if (!HasBaseline() && IsInteractive())
    {
        MessageBoxW(0,
#ifdef FUJU_X64_V4
            L"This program needs a processor with AVX-512 (the x86-64-v4 instruction set). "
#else
            L"This program needs a processor with AVX2 (the x86-64-v3 instruction set). "
#endif
            L"The processor of this computer does not have it, so the program cannot start.",
            L"Processor not supported", 0x10 /* MB_ICONERROR */);
    }
}

#pragma section(".CRT$XCU", long, read)
__declspec(allocate(".CRT$XCU")) void (__cdecl *const fuju_instruction_set_check)(void) = FujuCheckInstructionSet;
#pragma comment(linker, "/include:fuju_instruction_set_check")
