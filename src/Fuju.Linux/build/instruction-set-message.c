// Linked into linux-x64 Native AOT executables whose instruction-set baseline is x86-64-v3 or x86-64-v4, by
// InstructionSetMessage.targets (next to this file). Compiled with cc for plain x86-64, so that the check itself runs on
// any x86-64 processor; it needs only libc.
//
// Without it, on a processor that lacks the baseline the Native AOT runtime prints "The current CPU is missing one or
// more of the required instruction sets" to stderr and aborts before any managed code runs. Launched from a desktop
// entry, the user sees nothing. This runs earlier, as an initialiser of the executable (.init_array, at priority 101,
// the first an application may use, so before every initialiser without a priority; only those with a reserved one
// run before it: in a small application, a Rust standard-library entry at 99 that is a bare return), and on such a processor
// writes a message to stderr and tells the user through what the desktop offers. It then returns, and the runtime fails
// exactly as before. On a processor that has the baseline it costs five CPUID instructions and one XGETBV.
//
// The test is the one of the runtime (src/native/minipal/cpufeatures.c, minipal_getcpufeatures, .NET 11.0.0) or a part
// of it, never more: whenever this passes, so does the runtime's check, so a processor the runtime accepts never sees
// the message. On Linux the runtime trusts XGETBV for the operating system's AVX state (its IsAvxEnabled is always true),
// so the AVX2 and AVX-512 parts are the runtime's test exactly; only the x86-64-v2 part (SSE4.2, POPCNT), which the
// runtime reports separately, is left out, as in release-instruction-set-message.c of the Fuju package on Windows.
//
// The user is told by a shell (/bin/sh, started with posix_spawn in a session of its own, its standard streams on
// /dev/null) running the script below, and only when a display server is named (WAYLAND_DISPLAY or DISPLAY) and stderr
// is not a terminal (whoever reads a terminal reads the message there). In order, it uses the first that exists:
//   1. a dialog, like the message box on Windows: kdialog under KDE or LXQt, zenity elsewhere, then the other one.
//      It is started in the background and never waited for: it stays until the user closes it.
//   2. otherwise a notification (critical urgency, so that it stays): notify-send (libnotify); gdbus (GLib) calling
//      org.freedesktop.Notifications; gdbus calling the portal's org.freedesktop.portal.Notification (what a Flatpak
//      sandbox may reach); busctl (systemd) calling org.freedesktop.Notifications. Each is waited for, and the next is
//      tried when it fails.
// The process waits for the script for at most two seconds (a pipe the script closes when it is done), so that a
// notification is sent before the process dies where its helpers die with it (a Flatpak sandbox, a systemd unit), and
// never longer, whatever a helper does.
//
// FUJU_X64_V4 adds the AVX-512 part (x86-64-v4).
#if !defined(__x86_64__)
#error "instruction-set-message.c is for linux-x64 only."
#endif

#define _GNU_SOURCE
#include <cpuid.h>
#include <errno.h> // program_invocation_short_name
#include <fcntl.h>
#include <poll.h>
#include <spawn.h>
#include <stdlib.h>
#include <sys/uio.h>
#include <unistd.h>

extern char **environ;

#define BIT(r, n) (((r) >> (n)) & 1u)

static int fuju_has_baseline(void)
{
    unsigned a, b, c, d, max_leaf;
    unsigned xcr0, xcr0_high;

    __cpuid(0, max_leaf, b, c, d);
    __cpuid(1, a, b, c, d);
    // x86-64-v2 (the runtime's own minimum, which it reports separately) is not tested here.
    // OSXSAVE, AVX, F16C, FMA, MOVBE. OSXSAVE first: without it, XGETBV is an invalid instruction.
    if (!(BIT(c, 27) && BIT(c, 28) && BIT(c, 29) && BIT(c, 12) && BIT(c, 22)))
        return 0;
    __asm__("xgetbv" : "=a"(xcr0), "=d"(xcr0_high) : "c"(0));
    if ((xcr0 & 0x06) != 0x06) // the operating system saves XMM and YMM state
        return 0;
    __cpuid(0x80000000, a, b, c, d);
    if (a < 0x80000001u)
        return 0;
    __cpuid(0x80000001, a, b, c, d);
    if (!BIT(c, 5)) // LZCNT
        return 0;
    if (max_leaf < 7)
        return 0;
    __cpuid_count(7, 0, a, b, c, d);
    // AVX2, BMI1, BMI2
    if (!(BIT(b, 5) && BIT(b, 3) && BIT(b, 8)))
        return 0;
#ifdef FUJU_X64_V4
    // AVX512F, AVX512BW, AVX512CD, AVX512DQ, AVX512VL; the operating system saves opmask and ZMM state
    if (!(BIT(b, 16) && BIT(b, 30) && BIT(b, 28) && BIT(b, 17) && BIT(b, 31)))
        return 0;
    if ((xcr0 & 0xE6) != 0xE6)
        return 0;
#endif
    return 1;
}

#define FUJU_TITLE "Processor not supported"
#ifdef FUJU_X64_V4
#define FUJU_MESSAGE "This program needs a processor with AVX-512 (the x86-64-v4 instruction set). "
#else
#define FUJU_MESSAGE "This program needs a processor with AVX2 (the x86-64-v3 instruction set). "
#endif
#define FUJU_MESSAGE_END "The processor of this computer does not have it, so the program cannot start."

// $1 the title, $2 the message, $3 the program's name (letters, digits, '.', '_', '-' only, so that it can be quoted
// for gdbus). Descriptor 3 is the pipe the process waits on; closing it (and exiting) ends the wait.
static const char fuju_script[] =
    "h() { command -v \"$1\" >/dev/null 2>&1; }\n"
    "case \"$XDG_CURRENT_DESKTOP\" in *KDE*|*LXQt*) d='kdialog zenity';; *) d='zenity kdialog';; esac\n"
    "for c in $d; do\n"
    "  h $c || continue\n"
    "  if [ $c = zenity ]; then zenity --error --title=\"$1\" --text=\"$2\" 3>&- &\n"
    "  else kdialog --title \"$1\" --error \"$2\" 3>&- &\n"
    "  fi\n"
    "  exit 0\n"
    "done\n"
    "h notify-send && notify-send -u critical -a \"$3\" -i dialog-error \"$1\" \"$2\" && exit 0\n"
    "if h gdbus; then\n"
    "  gdbus call --session --timeout 2 --dest org.freedesktop.Notifications --object-path /org/freedesktop/Notifications"
    " --method org.freedesktop.Notifications.Notify \"'$3'\" 'uint32 0' \"'dialog-error'\" \"'$1'\" \"'$2'\" '@as []'"
    " \"{'urgency': <byte 2>}\" 'int32 0' && exit 0\n"
    "  gdbus call --session --timeout 2 --dest org.freedesktop.portal.Desktop --object-path /org/freedesktop/portal/desktop"
    " --method org.freedesktop.portal.Notification.AddNotification \"'$3-processor'\""
    " \"{'title': <'$1'>, 'body': <'$2'>, 'priority': <'urgent'>}\" && exit 0\n"
    "fi\n"
    "h busctl && busctl --user --timeout=2 call org.freedesktop.Notifications /org/freedesktop/Notifications"
    " org.freedesktop.Notifications Notify 'susssasa{sv}i' \"$3\" 0 dialog-error \"$1\" \"$2\" 0 1 urgency y 2 0\n";

static void fuju_tell_desktop(void)
{
    char name[64];
    const char *base = program_invocation_short_name;
    size_t n = 0;
    for (; base[n] && n < sizeof name - 1; n++)
    {
        char ch = base[n];
        name[n] = (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '.' || ch == '_' || ch == '-' ? ch : '_';
    }
    name[n] = 0;
    if (n == 0)
    {
        name[0] = '_';
        name[1] = 0;
    }

    int fds[2];
    if (pipe2(fds, O_CLOEXEC) != 0)
        return;
    posix_spawn_file_actions_t actions;
    posix_spawnattr_t attributes;
    posix_spawn_file_actions_init(&actions);
    posix_spawn_file_actions_addopen(&actions, 0, "/dev/null", O_RDONLY, 0);
    posix_spawn_file_actions_addopen(&actions, 1, "/dev/null", O_WRONLY, 0);
    posix_spawn_file_actions_adddup2(&actions, 1, 2);
    posix_spawn_file_actions_adddup2(&actions, fds[1], 3);
    posix_spawnattr_init(&attributes);
    posix_spawnattr_setflags(&attributes, POSIX_SPAWN_SETSID);
    char *argv[] = {"sh", "-c", (char *)fuju_script, "sh", FUJU_TITLE, FUJU_MESSAGE FUJU_MESSAGE_END, name, 0};
    pid_t pid;
    int started = posix_spawn(&pid, "/bin/sh", &actions, &attributes, argv, environ) == 0;
    posix_spawnattr_destroy(&attributes);
    posix_spawn_file_actions_destroy(&actions);
    close(fds[1]);
    if (started)
    {
        // Returns when the script has closed descriptor 3 (exited), or after two seconds. The script is not reaped: the
        // process is about to end, and it then belongs to whoever reaps orphans.
        struct pollfd done = {fds[0], POLLIN, 0};
        poll(&done, 1, 2000);
    }
    close(fds[0]);
}

__attribute__((constructor(101), used)) static void fuju_check_instruction_set(void)
{
    if (fuju_has_baseline())
        return;
    // The same strings as the script's arguments, which are then stored once.
    struct iovec line[] = {{FUJU_TITLE, sizeof FUJU_TITLE - 1}, {": ", 2},
                           {FUJU_MESSAGE FUJU_MESSAGE_END, sizeof FUJU_MESSAGE FUJU_MESSAGE_END - 1}, {"\n", 1}};
    ssize_t written = writev(2, line, 4);
    (void)written;
    if (isatty(2))
        return;
    const char *wayland = getenv("WAYLAND_DISPLAY");
    const char *x11 = getenv("DISPLAY");
    if ((wayland == 0 || *wayland == 0) && (x11 == 0 || *x11 == 0))
        return;
    fuju_tell_desktop();
}
