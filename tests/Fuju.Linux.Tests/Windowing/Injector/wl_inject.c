// Input for the Wayland window tests: a client of a wlroots compositor (sway) that creates a virtual pointer
// (wlr-virtual-pointer-unstable-v1), a virtual keyboard (virtual-keyboard-unstable-v1) and, with --im, an input
// method (input-method-unstable-v2), and drives them from commands on stdin, one per line:
//
//   keymap LAYOUT VARIANT OPTIONS    compile an xkb keymap ("-" for none) and send it to the virtual keyboard
//   key CODE down|up                 an evdev key code
//   mods DEPRESSED LATCHED LOCKED GROUP
//   extent W H                       the extent of absolute motion (the output's size)
//   move X Y                         absolute pointer motion
//   path X0 Y0 X1 Y1 N               N absolute motions from (X0, Y0) to (X1, Y1), each in a frame of its own
//   button CODE down|up              an evdev button code (272 left, 273 right, 274 middle)
//   axis v|h VALUE SOURCE [V120]     SOURCE: wheel, finger, continuous; V120 for wheels
//   axisstop v|h
//   frame
//   preedit BEGIN END TEXT...        input method: pending preedit (UTF-8 byte offsets)
//   commit TEXT...                   input method: pending commit string
//   delete BEFORE AFTER              input method: pending deletion of surrounding text (UTF-8 bytes)
//   done                             input method: zwp_input_method_v2.commit
//   sync                             nothing but the round trip
//
// After each command it makes a round trip and prints "ok". Input method events are printed as they arrive, as
// "event activate", "event deactivate", "event surrounding CURSOR ANCHOR TEXT", "event cause CAUSE",
// "event content_type HINT PURPOSE", "event done". Compiled and run by the tests
// (Wayland/Injector.targets); not part of any product.
#define _GNU_SOURCE
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <unistd.h>
#include <sys/mman.h>
#include <wayland-client.h>
#include <xkbcommon/xkbcommon.h>
#include "wlr-virtual-pointer-unstable-v1-client-protocol.h"
#include "virtual-keyboard-unstable-v1-client-protocol.h"
#include "input-method-unstable-v2-client-protocol.h"

static struct wl_seat *seat;
static struct zwlr_virtual_pointer_manager_v1 *pointer_manager;
static struct zwp_virtual_keyboard_manager_v1 *keyboard_manager;
static struct zwp_input_method_manager_v2 *im_manager;
static struct zwlr_virtual_pointer_v1 *pointer;
static struct zwp_virtual_keyboard_v1 *keyboard;
static struct zwp_input_method_v2 *im;
static uint32_t im_serial;
static uint32_t extent_w = 1024, extent_h = 768;

static uint32_t now_ms(void)
{
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    return (uint32_t)(ts.tv_sec * 1000 + ts.tv_nsec / 1000000);
}

static void global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version)
{
    (void)data;
    if (strcmp(interface, wl_seat_interface.name) == 0 && !seat)
        seat = wl_registry_bind(registry, name, &wl_seat_interface, 1);
    else if (strcmp(interface, zwlr_virtual_pointer_manager_v1_interface.name) == 0)
        pointer_manager = wl_registry_bind(registry, name, &zwlr_virtual_pointer_manager_v1_interface, version < 2 ? version : 2);
    else if (strcmp(interface, zwp_virtual_keyboard_manager_v1_interface.name) == 0)
        keyboard_manager = wl_registry_bind(registry, name, &zwp_virtual_keyboard_manager_v1_interface, 1);
    else if (strcmp(interface, zwp_input_method_manager_v2_interface.name) == 0)
        im_manager = wl_registry_bind(registry, name, &zwp_input_method_manager_v2_interface, 1);
}

static void global_remove(void *data, struct wl_registry *registry, uint32_t name)
{
    (void)data; (void)registry; (void)name;
}

static const struct wl_registry_listener registry_listener = { global, global_remove };

static void im_activate(void *data, struct zwp_input_method_v2 *m) { (void)data; (void)m; printf("event activate\n"); }
static void im_deactivate(void *data, struct zwp_input_method_v2 *m) { (void)data; (void)m; printf("event deactivate\n"); }
static void im_surrounding(void *data, struct zwp_input_method_v2 *m, const char *text, uint32_t cursor, uint32_t anchor)
{
    (void)data; (void)m;
    printf("event surrounding %u %u %s\n", cursor, anchor, text);
}
static void im_cause(void *data, struct zwp_input_method_v2 *m, uint32_t cause) { (void)data; (void)m; printf("event cause %u\n", cause); }
static void im_content_type(void *data, struct zwp_input_method_v2 *m, uint32_t hint, uint32_t purpose)
{
    (void)data; (void)m;
    printf("event content_type %u %u\n", hint, purpose);
}
static void im_done(void *data, struct zwp_input_method_v2 *m) { (void)data; (void)m; im_serial++; printf("event done\n"); }
static void im_unavailable(void *data, struct zwp_input_method_v2 *m) { (void)data; (void)m; printf("event unavailable\n"); }

static const struct zwp_input_method_v2_listener im_listener = {
    im_activate, im_deactivate, im_surrounding, im_cause, im_content_type, im_done, im_unavailable,
};

static int send_keymap(const char *layout, const char *variant, const char *options)
{
    struct xkb_context *context = xkb_context_new(XKB_CONTEXT_NO_FLAGS);
    struct xkb_rule_names names = { NULL, NULL, layout, variant, options };
    struct xkb_keymap *keymap = xkb_keymap_new_from_names(context, &names, XKB_KEYMAP_COMPILE_NO_FLAGS);
    if (!keymap)
        return -1;
    char *text = xkb_keymap_get_as_string(keymap, XKB_KEYMAP_FORMAT_TEXT_V1);
    size_t size = strlen(text) + 1;
    int fd = memfd_create("fuju-inject-keymap", MFD_CLOEXEC);
    if (fd < 0 || ftruncate(fd, (off_t)size) != 0)
        return -1;
    void *map = mmap(NULL, size, PROT_READ | PROT_WRITE, MAP_SHARED, fd, 0);
    memcpy(map, text, size);
    munmap(map, size);
    zwp_virtual_keyboard_v1_keymap(keyboard, WL_KEYBOARD_KEYMAP_FORMAT_XKB_V1, fd, (uint32_t)size);
    close(fd);
    free(text);
    xkb_keymap_unref(keymap);
    xkb_context_unref(context);
    return 0;
}

static const char *dash(const char *s) { return s && strcmp(s, "-") != 0 ? s : NULL; }

int main(int argc, char **argv)
{
    int with_im = argc > 1 && strcmp(argv[1], "--im") == 0;
    setvbuf(stdout, NULL, _IOLBF, 0);
    struct wl_display *display = wl_display_connect(NULL);
    if (!display)
    {
        fprintf(stderr, "wl_inject: cannot connect\n");
        return 1;
    }
    struct wl_registry *registry = wl_display_get_registry(display);
    wl_registry_add_listener(registry, &registry_listener, NULL);
    wl_display_roundtrip(display);
    if (!seat || !pointer_manager || !keyboard_manager || (with_im && !im_manager))
    {
        fprintf(stderr, "wl_inject: the compositor lacks a seat, a virtual pointer, a virtual keyboard or an input method manager\n");
        return 1;
    }
    pointer = zwlr_virtual_pointer_manager_v1_create_virtual_pointer(pointer_manager, seat);
    keyboard = zwp_virtual_keyboard_manager_v1_create_virtual_keyboard(keyboard_manager, seat);
    if (with_im)
    {
        im = zwp_input_method_manager_v2_get_input_method(im_manager, seat);
        zwp_input_method_v2_add_listener(im, &im_listener, NULL);
    }
    // A keymap first: a virtual keyboard without one is not a keyboard yet.
    send_keymap("us", NULL, NULL);
    wl_display_roundtrip(display);
    printf("ready\n");

    char line[4096];
    while (fgets(line, sizeof line, stdin))
    {
        line[strcspn(line, "\n")] = 0;
        char *rest = NULL;
        char *command = strtok_r(line, " ", &rest);
        if (!command)
            continue;
        int ok = 1;
        if (strcmp(command, "keymap") == 0)
        {
            char *layout = strtok_r(NULL, " ", &rest);
            char *variant = strtok_r(NULL, " ", &rest);
            char *options = strtok_r(NULL, " ", &rest);
            ok = send_keymap(dash(layout), dash(variant), dash(options)) == 0;
        }
        else if (strcmp(command, "key") == 0)
        {
            uint32_t code = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            char *state = strtok_r(NULL, " ", &rest);
            zwp_virtual_keyboard_v1_key(keyboard, now_ms(), code, strcmp(state, "down") == 0 ? WL_KEYBOARD_KEY_STATE_PRESSED : WL_KEYBOARD_KEY_STATE_RELEASED);
        }
        else if (strcmp(command, "mods") == 0)
        {
            uint32_t d = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t la = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t lo = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t g = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            zwp_virtual_keyboard_v1_modifiers(keyboard, d, la, lo, g);
        }
        else if (strcmp(command, "extent") == 0)
        {
            extent_w = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            extent_h = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
        }
        else if (strcmp(command, "move") == 0)
        {
            uint32_t x = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t y = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            zwlr_virtual_pointer_v1_motion_absolute(pointer, now_ms(), x, y, extent_w, extent_h);
            zwlr_virtual_pointer_v1_frame(pointer);
        }
        else if (strcmp(command, "path") == 0)
        {
            uint32_t x0 = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t y0 = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t x1 = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t y1 = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            int n = atoi(strtok_r(NULL, " ", &rest));
            for (int i = 1; i <= n; i++)
            {
                uint32_t x = x0 + (uint32_t)((int64_t)((int)x1 - (int)x0) * i / n);
                uint32_t y = y0 + (uint32_t)((int64_t)((int)y1 - (int)y0) * i / n);
                zwlr_virtual_pointer_v1_motion_absolute(pointer, now_ms(), x, y, extent_w, extent_h);
                zwlr_virtual_pointer_v1_frame(pointer);
            }
        }
        else if (strcmp(command, "button") == 0)
        {
            uint32_t code = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            char *state = strtok_r(NULL, " ", &rest);
            zwlr_virtual_pointer_v1_button(pointer, now_ms(), code, strcmp(state, "down") == 0 ? WL_POINTER_BUTTON_STATE_PRESSED : WL_POINTER_BUTTON_STATE_RELEASED);
            zwlr_virtual_pointer_v1_frame(pointer);
        }
        else if (strcmp(command, "axis") == 0)
        {
            char *which = strtok_r(NULL, " ", &rest);
            double value = atof(strtok_r(NULL, " ", &rest));
            char *source = strtok_r(NULL, " ", &rest);
            char *v120 = strtok_r(NULL, " ", &rest);
            uint32_t axis = which[0] == 'v' ? WL_POINTER_AXIS_VERTICAL_SCROLL : WL_POINTER_AXIS_HORIZONTAL_SCROLL;
            uint32_t src = strcmp(source, "wheel") == 0 ? WL_POINTER_AXIS_SOURCE_WHEEL
                : strcmp(source, "finger") == 0 ? WL_POINTER_AXIS_SOURCE_FINGER : WL_POINTER_AXIS_SOURCE_CONTINUOUS;
            zwlr_virtual_pointer_v1_axis_source(pointer, src);
            if (v120)
                zwlr_virtual_pointer_v1_axis_discrete(pointer, now_ms(), axis, wl_fixed_from_double(value), atoi(v120) / 120);
            else
                zwlr_virtual_pointer_v1_axis(pointer, now_ms(), axis, wl_fixed_from_double(value));
            zwlr_virtual_pointer_v1_frame(pointer);
        }
        else if (strcmp(command, "axisstop") == 0)
        {
            char *which = strtok_r(NULL, " ", &rest);
            zwlr_virtual_pointer_v1_axis_source(pointer, WL_POINTER_AXIS_SOURCE_FINGER);
            zwlr_virtual_pointer_v1_axis_stop(pointer, now_ms(), which[0] == 'v' ? WL_POINTER_AXIS_VERTICAL_SCROLL : WL_POINTER_AXIS_HORIZONTAL_SCROLL);
            zwlr_virtual_pointer_v1_frame(pointer);
        }
        else if (strcmp(command, "frame") == 0)
        {
            zwlr_virtual_pointer_v1_frame(pointer);
        }
        else if (strcmp(command, "preedit") == 0 && im)
        {
            int32_t begin = atoi(strtok_r(NULL, " ", &rest));
            int32_t end = atoi(strtok_r(NULL, " ", &rest));
            zwp_input_method_v2_set_preedit_string(im, rest ? rest : "", begin, end);
        }
        else if (strcmp(command, "commit") == 0 && im)
        {
            zwp_input_method_v2_commit_string(im, rest ? rest : "");
        }
        else if (strcmp(command, "delete") == 0 && im)
        {
            uint32_t before = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            uint32_t after = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            zwp_input_method_v2_delete_surrounding_text(im, before, after);
        }
        else if (strcmp(command, "done") == 0 && im)
        {
            zwp_input_method_v2_commit(im, im_serial);
        }
        else if (strcmp(command, "sync") != 0)
        {
            ok = 0;
        }
        if (wl_display_roundtrip(display) < 0)
        {
            fprintf(stderr, "wl_inject: the connection failed\n");
            return 1;
        }
        printf(ok ? "ok\n" : "error\n");
    }
    wl_display_disconnect(display);
    return 0;
}
