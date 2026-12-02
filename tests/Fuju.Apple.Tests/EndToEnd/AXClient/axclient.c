// An out-of-process Accessibility API client, as VoiceOver and the Accessibility Inspector are: prints the AX tree of
// a process's windows ("role 'title' = value", indented), presses the buttons named on the command line, waits, and
// prints the tree again. Built and run by CounterAccessibilityTests; it needs the accessibility permission, which
// macOS grants it through the application responsible for the test run.
//   axclient <pid> [button-title...]
//   axclient <pid> --passes <n>      walks the tree n times, 200 ms apart, pressing nothing
#include <ApplicationServices/ApplicationServices.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>

static void text(CFTypeRef value, char *out, size_t size) {
    out[0] = 0;
    if (!value) return;
    CFStringRef s = CFGetTypeID(value) == CFStringGetTypeID() ? (CFStringRef)CFRetain(value) : CFCopyDescription(value);
    CFStringGetCString(s, out, (CFIndex)size, kCFStringEncodingUTF8);
    CFRelease(s);
}

static void attribute(AXUIElementRef e, CFStringRef name, char *out, size_t size) {
    CFTypeRef value = NULL;
    out[0] = 0;
    if (AXUIElementCopyAttributeValue(e, name, &value) == kAXErrorSuccess && value) {
        text(value, out, size);
        CFRelease(value);
    }
}

static void walk(AXUIElementRef e, int depth, int argc, char **argv, int press) {
    char role[128], title[256], value[256], description[256];
    attribute(e, kAXRoleAttribute, role, sizeof role);
    attribute(e, kAXTitleAttribute, title, sizeof title);
    attribute(e, kAXDescriptionAttribute, description, sizeof description);
    attribute(e, kAXValueAttribute, value, sizeof value);
    printf("%*s%s '%s'%s%s\n", depth * 2, "", role, title[0] ? title : description, value[0] ? " = " : "", value);
    if (press && strcmp(role, "AXButton") == 0) {
        for (int i = 2; i < argc; i++) {
            if (strcmp(title, argv[i]) == 0 || strcmp(description, argv[i]) == 0)
                printf("press '%s': %d\n", argv[i], (int)AXUIElementPerformAction(e, kAXPressAction));
        }
    }
    CFArrayRef children = NULL;
    if (depth < 8 && AXUIElementCopyAttributeValue(e, kAXChildrenAttribute, (CFTypeRef *)&children) == kAXErrorSuccess && children) {
        for (CFIndex i = 0; i < CFArrayGetCount(children); i++)
            walk((AXUIElementRef)CFArrayGetValueAtIndex(children, i), depth + 1, argc, argv, press);
        CFRelease(children);
    }
}

int main(int argc, char **argv) {
    if (argc < 2) return 2;
    if (!AXIsProcessTrusted()) { printf("untrusted\n"); return 3; }
    AXUIElementRef app = AXUIElementCreateApplication(atoi(argv[1]));
    CFArrayRef windows = NULL;
    if (AXUIElementCopyAttributeValue(app, kAXWindowsAttribute, (CFTypeRef *)&windows) != kAXErrorSuccess || !windows) { printf("no windows\n"); return 4; }
    int passes = argc > 3 && strcmp(argv[2], "--passes") == 0 ? atoi(argv[3]) : 0;
    if (passes > 0) {
        for (int pass = 0; pass < passes; pass++) {
            printf("== pass %d\n", pass);
            CFArrayRef current = NULL;
            if (AXUIElementCopyAttributeValue(app, kAXWindowsAttribute, (CFTypeRef *)&current) == kAXErrorSuccess && current) {
                for (CFIndex i = 0; i < CFArrayGetCount(current); i++)
                    walk((AXUIElementRef)CFArrayGetValueAtIndex(current, i), 0, 0, argv, 0);
                CFRelease(current);
            }
            fflush(stdout);
            usleep(200000);
        }
    } else {
        for (int pass = 0; pass < 2; pass++) {
            printf("== %s\n", pass == 0 ? "before" : "after");
            for (CFIndex i = 0; i < CFArrayGetCount(windows); i++)
                walk((AXUIElementRef)CFArrayGetValueAtIndex(windows, i), 0, argc, argv, pass == 0);
            fflush(stdout);
            usleep(400000);
        }
    }
    CFRelease(windows);
    CFRelease(app);
    return 0;
}
