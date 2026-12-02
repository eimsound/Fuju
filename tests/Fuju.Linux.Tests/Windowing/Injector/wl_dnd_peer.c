// Another Wayland client for the drag-and-drop tests: an xdg toplevel with a solid shm buffer that can start a drag
// (wl_data_source) from a press on it and take drops (wl_data_device), driven by commands on stdin, one per line:
//
//   window W H TITLE        create and map the toplevel, W x H logical pixels
//   offer TYPE TEXT...      add a type to the next drag, with the bytes it sends (the rest of the line; \n and \r
//                           are written as escapes)
//   actions N               the next drag's actions (wl_data_device_manager.dnd_action bits, default 1: copy)
//   drag                    start the drag from the last press on the window (after a round trip that receives it)
//   accept TYPE N P         answer drags over the window: accept TYPE (or "-": none), set_actions(N, P)
//   sync                    nothing but the round trip
//
// It prints "ok" after each command, and events as they happen: "event target TYPE", "event action N",
// "event send TYPE", "event dropped", "event finished", "event cancelled" for its own drag; "event enter TYPE...",
// "event motion X Y", "event leave", "event drop", "event offer_action N", "event data TYPE TEXT" (escaped) for drags
// over it (on a drop it reads the accepted type, then finishes and destroys the offer), and "event pointer_enter" and
// "event press" when the pointer enters its window and presses on it. Compiled and run by the tests
// (Injector.targets); not part of any product.
#define _GNU_SOURCE
#include <errno.h>
#include <poll.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <sys/mman.h>
#include <wayland-client.h>
#include "xdg-shell-client-protocol.h"

static struct wl_display *display;
static struct wl_compositor *compositor;
static struct wl_shm *shm;
static struct wl_seat *seat;
static struct xdg_wm_base *wm_base;
static struct wl_data_device_manager *manager;
static struct wl_data_device *device;
static struct wl_pointer *pointer;
static struct wl_surface *surface;
static struct xdg_surface *xsurface;
static struct xdg_toplevel *toplevel;
static int configured;
static uint32_t press_serial;

#define MAX_TYPES 16
static char *types[MAX_TYPES];
static char *datas[MAX_TYPES];
static int type_count;
static uint32_t drag_actions = WL_DATA_DEVICE_MANAGER_DND_ACTION_COPY;
static struct wl_data_source *source;

static char accept_type[256] = "-";
static uint32_t accept_actions, accept_preferred;
static struct wl_data_offer *offer, *introduced;
static uint32_t enter_serial;
static char offer_types[2048];
static char introduced_types[2048];

static void print_escaped(const char *prefix, const char *type, const char *text, size_t length)
{
    printf("%s %s ", prefix, type);
    for (size_t i = 0; i < length; i++)
    {
        unsigned char c = (unsigned char)text[i];
        if (c == '\n') printf("\\n");
        else if (c == '\r') printf("\\r");
        else if (c == '\\') printf("\\\\");
        else if (c < 0x20) printf("\\x%02x", c);
        else putchar(c);
    }
    printf("\n");
}

static char *unescape(const char *text)
{
    char *out = malloc(strlen(text) + 1), *o = out;
    for (const char *p = text; *p; p++)
    {
        if (*p == '\\' && p[1] == 'n') { *o++ = '\n'; p++; }
        else if (*p == '\\' && p[1] == 'r') { *o++ = '\r'; p++; }
        else *o++ = *p;
    }
    *o = 0;
    return out;
}

// ---- Registry ----

static void global(void *data, struct wl_registry *registry, uint32_t name, const char *interface, uint32_t version)
{
    (void)data;
    if (strcmp(interface, wl_compositor_interface.name) == 0)
        compositor = wl_registry_bind(registry, name, &wl_compositor_interface, 4);
    else if (strcmp(interface, wl_shm_interface.name) == 0)
        shm = wl_registry_bind(registry, name, &wl_shm_interface, 1);
    else if (strcmp(interface, wl_seat_interface.name) == 0 && !seat)
        seat = wl_registry_bind(registry, name, &wl_seat_interface, version < 5 ? version : 5);
    else if (strcmp(interface, xdg_wm_base_interface.name) == 0)
        wm_base = wl_registry_bind(registry, name, &xdg_wm_base_interface, 1);
    else if (strcmp(interface, wl_data_device_manager_interface.name) == 0)
        manager = wl_registry_bind(registry, name, &wl_data_device_manager_interface, version < 3 ? version : 3);
}

static void global_remove(void *data, struct wl_registry *registry, uint32_t name) { (void)data; (void)registry; (void)name; }
static const struct wl_registry_listener registry_listener = { global, global_remove };

static void ping(void *data, struct xdg_wm_base *base, uint32_t serial) { (void)data; xdg_wm_base_pong(base, serial); }
static const struct xdg_wm_base_listener wm_base_listener = { ping };

// ---- Pointer: only the press serial matters ----

static void p_enter(void *d, struct wl_pointer *p, uint32_t s, struct wl_surface *f, wl_fixed_t x, wl_fixed_t y) { (void)d; (void)p; (void)s; (void)f; (void)x; (void)y; printf("event pointer_enter\n"); }
static void p_leave(void *d, struct wl_pointer *p, uint32_t s, struct wl_surface *f) { (void)d; (void)p; (void)s; (void)f; }
static void p_motion(void *d, struct wl_pointer *p, uint32_t t, wl_fixed_t x, wl_fixed_t y) { (void)d; (void)p; (void)t; (void)x; (void)y; }
static void p_button(void *d, struct wl_pointer *p, uint32_t serial, uint32_t t, uint32_t b, uint32_t state)
{
    (void)d; (void)p; (void)t; (void)b;
    if (state == WL_POINTER_BUTTON_STATE_PRESSED)
    {
        press_serial = serial;
        printf("event press\n");
    }
}
static void p_axis(void *d, struct wl_pointer *p, uint32_t t, uint32_t a, wl_fixed_t v) { (void)d; (void)p; (void)t; (void)a; (void)v; }
static void p_frame(void *d, struct wl_pointer *p) { (void)d; (void)p; }
static void p_axis_source(void *d, struct wl_pointer *p, uint32_t s) { (void)d; (void)p; (void)s; }
static void p_axis_stop(void *d, struct wl_pointer *p, uint32_t t, uint32_t a) { (void)d; (void)p; (void)t; (void)a; }
static void p_axis_discrete(void *d, struct wl_pointer *p, uint32_t a, int32_t v) { (void)d; (void)p; (void)a; (void)v; }
static const struct wl_pointer_listener pointer_listener = {
    p_enter, p_leave, p_motion, p_button, p_axis, p_frame, p_axis_source, p_axis_stop, p_axis_discrete,
};

static void capabilities(void *data, struct wl_seat *s, uint32_t caps)
{
    (void)data;
    if ((caps & WL_SEAT_CAPABILITY_POINTER) && !pointer)
    {
        pointer = wl_seat_get_pointer(s);
        wl_pointer_add_listener(pointer, &pointer_listener, NULL);
    }
}
static void seat_name(void *data, struct wl_seat *s, const char *name) { (void)data; (void)s; (void)name; }
static const struct wl_seat_listener seat_listener = { capabilities, seat_name };

// ---- The toplevel ----

static void xs_configure(void *data, struct xdg_surface *xs, uint32_t serial)
{
    (void)data;
    xdg_surface_ack_configure(xs, serial);
    configured = 1;
}
static const struct xdg_surface_listener xsurface_listener = { xs_configure };
static void tl_configure(void *d, struct xdg_toplevel *t, int32_t w, int32_t h, struct wl_array *s) { (void)d; (void)t; (void)w; (void)h; (void)s; }
static void tl_close(void *d, struct xdg_toplevel *t) { (void)d; (void)t; }
static const struct xdg_toplevel_listener toplevel_listener = { tl_configure, tl_close };

static int create_window(int width, int height, const char *title)
{
    surface = wl_compositor_create_surface(compositor);
    xsurface = xdg_wm_base_get_xdg_surface(wm_base, surface);
    xdg_surface_add_listener(xsurface, &xsurface_listener, NULL);
    toplevel = xdg_surface_get_toplevel(xsurface);
    xdg_toplevel_add_listener(toplevel, &toplevel_listener, NULL);
    xdg_toplevel_set_title(toplevel, title);
    xdg_toplevel_set_app_id(toplevel, "fuju-dnd-peer");
    wl_surface_commit(surface);
    while (!configured)
        if (wl_display_dispatch(display) < 0)
            return -1;
    int stride = width * 4, size = stride * height;
    int fd = memfd_create("fuju-dnd-peer", MFD_CLOEXEC);
    if (fd < 0 || ftruncate(fd, size) != 0)
        return -1;
    uint32_t *pixels = mmap(NULL, (size_t)size, PROT_READ | PROT_WRITE, MAP_SHARED, fd, 0);
    for (int i = 0; i < width * height; i++)
        pixels[i] = 0xFF30A050;
    munmap(pixels, (size_t)size);
    struct wl_shm_pool *pool = wl_shm_create_pool(shm, fd, size);
    struct wl_buffer *buffer = wl_shm_pool_create_buffer(pool, 0, width, height, stride, WL_SHM_FORMAT_ARGB8888);
    wl_shm_pool_destroy(pool);
    close(fd);
    wl_surface_attach(surface, buffer, 0, 0);
    wl_surface_damage(surface, 0, 0, width, height);
    wl_surface_commit(surface);
    return wl_display_roundtrip(display) < 0 ? -1 : 0;
}

// ---- Its drag ----

static void s_target(void *d, struct wl_data_source *s, const char *type) { (void)d; (void)s; printf("event target %s\n", type ? type : "-"); }
static void s_send(void *d, struct wl_data_source *s, const char *type, int32_t fd)
{
    (void)d; (void)s;
    printf("event send %s\n", type);
    for (int i = 0; i < type_count; i++)
    {
        if (strcmp(types[i], type) == 0)
        {
            size_t length = strlen(datas[i]), written = 0;
            while (written < length)
            {
                ssize_t n = write(fd, datas[i] + written, length - written);
                if (n <= 0)
                    break;
                written += (size_t)n;
            }
            break;
        }
    }
    close(fd);
}
static void s_cancelled(void *d, struct wl_data_source *s) { (void)d; printf("event cancelled\n"); wl_data_source_destroy(s); source = NULL; }
static void s_dropped(void *d, struct wl_data_source *s) { (void)d; (void)s; printf("event dropped\n"); }
static void s_finished(void *d, struct wl_data_source *s) { (void)d; printf("event finished\n"); wl_data_source_destroy(s); source = NULL; }
static void s_action(void *d, struct wl_data_source *s, uint32_t action) { (void)d; (void)s; printf("event action %u\n", action); }
static const struct wl_data_source_listener source_listener = { s_target, s_send, s_cancelled, s_dropped, s_finished, s_action };

// ---- Drags over it ----

static void o_offer(void *d, struct wl_data_offer *o, const char *type)
{
    (void)d;
    if (o == introduced && strlen(introduced_types) + strlen(type) + 2 < sizeof introduced_types)
    {
        strcat(introduced_types, " ");
        strcat(introduced_types, type);
    }
}
static void o_source_actions(void *d, struct wl_data_offer *o, uint32_t a) { (void)d; (void)o; (void)a; }
static void o_action(void *d, struct wl_data_offer *o, uint32_t a) { (void)d; (void)o; printf("event offer_action %u\n", a); }
static const struct wl_data_offer_listener offer_listener = { o_offer, o_source_actions, o_action };

static void answer(void)
{
    if (!offer)
        return;
    wl_data_offer_accept(offer, enter_serial, strcmp(accept_type, "-") == 0 ? NULL : accept_type);
    if (wl_data_offer_get_version(offer) >= 3)
        wl_data_offer_set_actions(offer, accept_actions, accept_preferred);
}

static void d_data_offer(void *d, struct wl_data_device *dev, struct wl_data_offer *o)
{
    (void)d; (void)dev;
    introduced = o;
    introduced_types[0] = 0;
    wl_data_offer_add_listener(o, &offer_listener, NULL);
}
static void d_enter(void *d, struct wl_data_device *dev, uint32_t serial, struct wl_surface *s, wl_fixed_t x, wl_fixed_t y, struct wl_data_offer *o)
{
    (void)d; (void)dev; (void)s; (void)x; (void)y;
    offer = o;
    enter_serial = serial;
    strcpy(offer_types, o == introduced ? introduced_types : "");
    answer();
    wl_display_flush(display);
    printf("event enter%s\n", offer_types);
}
static void d_leave(void *d, struct wl_data_device *dev)
{
    (void)d; (void)dev;
    printf("event leave\n");
    if (offer)
        wl_data_offer_destroy(offer);
    offer = NULL;
}
static void d_motion(void *d, struct wl_data_device *dev, uint32_t t, wl_fixed_t x, wl_fixed_t y)
{
    (void)d; (void)dev; (void)t;
    printf("event motion %d %d\n", wl_fixed_to_int(x), wl_fixed_to_int(y));
}
static void d_drop(void *d, struct wl_data_device *dev)
{
    (void)d; (void)dev;
    printf("event drop\n");
    if (!offer)
        return;
    if (strcmp(accept_type, "-") != 0)
    {
        int fds[2];
        if (pipe(fds) == 0)
        {
            wl_data_offer_receive(offer, accept_type, fds[1]);
            wl_display_flush(display);
            close(fds[1]);
            // The source is another process, which writes from its own loop: the read may block.
            char buffer[65536];
            size_t length = 0;
            ssize_t n;
            while (length < sizeof buffer && (n = read(fds[0], buffer + length, sizeof buffer - length)) > 0)
                length += (size_t)n;
            close(fds[0]);
            print_escaped("event data", accept_type, buffer, length);
        }
        if (wl_data_offer_get_version(offer) >= 3)
            wl_data_offer_finish(offer);
    }
    wl_data_offer_destroy(offer);
    offer = NULL;
}
static void d_selection(void *d, struct wl_data_device *dev, struct wl_data_offer *o)
{
    (void)d; (void)dev;
    if (o && o != offer)
        wl_data_offer_destroy(o);
}
static const struct wl_data_device_listener device_listener = { d_data_offer, d_enter, d_leave, d_motion, d_drop, d_selection };

int main(void)
{
    setvbuf(stdout, NULL, _IOLBF, 0);
    display = wl_display_connect(NULL);
    if (!display)
    {
        fprintf(stderr, "wl_dnd_peer: cannot connect\n");
        return 1;
    }
    struct wl_registry *registry = wl_display_get_registry(display);
    wl_registry_add_listener(registry, &registry_listener, NULL);
    wl_display_roundtrip(display);
    if (!compositor || !shm || !seat || !wm_base || !manager)
    {
        fprintf(stderr, "wl_dnd_peer: the compositor lacks a global\n");
        return 1;
    }
    xdg_wm_base_add_listener(wm_base, &wm_base_listener, NULL);
    wl_seat_add_listener(seat, &seat_listener, NULL);
    device = wl_data_device_manager_get_data_device(manager, seat);
    wl_data_device_add_listener(device, &device_listener, NULL);
    wl_display_roundtrip(display);
    printf("ready\n");

    char line[8192];
    size_t filled = 0;
    struct pollfd fds[2] = { { 0, POLLIN, 0 }, { wl_display_get_fd(display), POLLIN, 0 } };
    for (;;)
    {
        while (wl_display_prepare_read(display) != 0)
            wl_display_dispatch_pending(display);
        wl_display_flush(display);
        if (poll(fds, 2, -1) < 0 && errno != EINTR)
        {
            wl_display_cancel_read(display);
            return 1;
        }
        if (fds[1].revents & POLLIN)
            wl_display_read_events(display);
        else
            wl_display_cancel_read(display);
        wl_display_dispatch_pending(display);
        if (!(fds[0].revents & (POLLIN | POLLHUP)))
            continue;
        ssize_t n = read(0, line + filled, sizeof line - 1 - filled);
        if (n <= 0)
            break;
        filled += (size_t)n;
        char *end;
        while ((end = memchr(line, '\n', filled)) != NULL)
        {
            *end = 0;
            char command_line[8192];
            strcpy(command_line, line);
            size_t used = (size_t)(end - line) + 1;
            memmove(line, line + used, filled - used);
            filled -= used;

            char *rest = NULL;
            char *command = strtok_r(command_line, " ", &rest);
            int ok = 1;
            if (!command)
                continue;
            if (strcmp(command, "window") == 0)
            {
                int w = atoi(strtok_r(NULL, " ", &rest));
                int h = atoi(strtok_r(NULL, " ", &rest));
                ok = create_window(w, h, rest && *rest ? rest : "peer") == 0;
            }
            else if (strcmp(command, "offer") == 0 && type_count < MAX_TYPES)
            {
                char *type = strtok_r(NULL, " ", &rest);
                types[type_count] = strdup(type);
                datas[type_count] = unescape(rest ? rest : "");
                type_count++;
            }
            else if (strcmp(command, "actions") == 0)
            {
                drag_actions = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
            }
            else if (strcmp(command, "drag") == 0)
            {
                wl_display_roundtrip(display);
                source = wl_data_device_manager_create_data_source(manager);
                wl_data_source_add_listener(source, &source_listener, NULL);
                for (int i = 0; i < type_count; i++)
                    wl_data_source_offer(source, types[i]);
                if (wl_data_source_get_version(source) >= 3)
                    wl_data_source_set_actions(source, drag_actions);
                wl_data_device_start_drag(device, source, surface, NULL, press_serial);
            }
            else if (strcmp(command, "accept") == 0)
            {
                snprintf(accept_type, sizeof accept_type, "%s", strtok_r(NULL, " ", &rest));
                accept_actions = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
                accept_preferred = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
                answer();
            }
            else if (strcmp(command, "sync") != 0)
            {
                ok = 0;
            }
            if (wl_display_roundtrip(display) < 0)
            {
                fprintf(stderr, "wl_dnd_peer: the connection failed\n");
                return 1;
            }
            printf(ok ? "ok\n" : "error\n");
        }
    }
    wl_display_disconnect(display);
    return 0;
}
