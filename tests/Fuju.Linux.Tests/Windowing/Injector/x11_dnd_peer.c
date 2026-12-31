// Another X11 client for the drag-and-drop tests: an XDND-aware window that takes drops, and an XDND source driven
// by explicit messages (no pointer), by commands on stdin, one per line:
//
//   window W H TITLE           create and map an XdndAware (version 5) window; prints "event window ID"
//   offer TYPE TEXT...         add a type to the source, with its bytes (the rest of the line; \n and \r as escapes)
//   big TYPE N                 add a type whose bytes are N times the letter 'x' (for INCR transfers)
//   directsave NAME TEXT...    offer a file through XdndDirectSave0, written where the target says; TEXT "-": fail to
//   enter TARGET               own XdndSelection and send XdndEnter (the type list as a property beyond three types)
//   position TARGET X Y ACTION send XdndPosition at root X Y with an action (copy, move, link, ask)
//   positions TARGET X Y N ACTION  send N XdndPositions along a row from root X Y, without waiting for statuses
//   leave TARGET               send XdndLeave
//   drop TARGET                send XdndDrop
//   accept TYPE ACTION         answer drags over the window: accept TYPE ("-": refuse) with ACTION
//   xsettings NAME VALUE       be the XSETTINGS manager of screen 0 with one integer setting (set again: a change)
//   sync                       a round trip
//
// It prints "ok" after each command, and events as they happen: "event status ACCEPT ACTION" and
// "event finished ACCEPT ACTION" for its messages, "event request TYPE" when its selection is converted; for drags
// over its window "event enter TYPE...", "event position X Y ACTION", "event leave", "event drop", and
// "event data TYPE LENGTH TEXT" (escaped, at most 200 bytes shown) once it has read the accepted type (INCR included)
// and sent XdndFinished. Compiled and run by the tests (Injector.targets); not part of any product.
#define _GNU_SOURCE
#include <errno.h>
#include <poll.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <unistd.h>
#include <xcb/xcb.h>

static xcb_connection_t *c;
static xcb_screen_t *screen;
static xcb_window_t window;

#define MAX_TYPES 16
static xcb_atom_t types[MAX_TYPES];
static char *datas[MAX_TYPES];
static size_t lengths[MAX_TYPES];
static int type_count;

static char direct_name[256];
static char *direct_text;
static size_t direct_length;

static char accept_type[256] = "-";
static xcb_atom_t accept_action;
static xcb_window_t drag_source;
static uint32_t drop_time;

static unsigned char *incoming;
static size_t incoming_length;
static int incoming_incr;

static xcb_atom_t atom(const char *name)
{
    xcb_intern_atom_reply_t *r = xcb_intern_atom_reply(c, xcb_intern_atom(c, 0, (uint16_t)strlen(name), name), NULL);
    xcb_atom_t a = r ? r->atom : 0;
    free(r);
    return a;
}

static xcb_window_t settings_window;
static uint32_t settings_serial;

static void set_xsettings(const char *name, uint32_t value)
{
    if (!settings_window)
    {
        settings_window = xcb_generate_id(c);
        xcb_create_window(c, XCB_COPY_FROM_PARENT, settings_window, screen->root, -10, -10, 1, 1, 0,
            XCB_WINDOW_CLASS_INPUT_ONLY, screen->root_visual, 0, NULL);
        xcb_set_selection_owner(c, settings_window, atom("_XSETTINGS_S0"), XCB_CURRENT_TIME);
    }
    // Little-endian: byte order, 3 pad, serial, count; then the setting: type 0 (integer), pad, name length, the name
    // padded to 4, its last-change serial, the value.
    size_t name_length = strlen(name), padded = (name_length + 3) & ~(size_t)3;
    size_t size = 12 + 4 + padded + 4 + 4;
    unsigned char *blob = calloc(1, size);
    uint32_t serial = ++settings_serial, count = 1;
    memcpy(blob + 4, &serial, 4);
    memcpy(blob + 8, &count, 4);
    uint16_t n = (uint16_t)name_length;
    memcpy(blob + 14, &n, 2);
    memcpy(blob + 16, name, name_length);
    memcpy(blob + 16 + padded, &serial, 4);
    memcpy(blob + 20 + padded, &value, 4);
    xcb_atom_t settings = atom("_XSETTINGS_SETTINGS");
    xcb_change_property(c, XCB_PROP_MODE_REPLACE, settings_window, settings, settings, 8, (uint32_t)size, blob);
    free(blob);
    xcb_flush(c);
}

static void atom_name(xcb_atom_t a, char *out, size_t size)
{
    xcb_get_atom_name_reply_t *r = xcb_get_atom_name_reply(c, xcb_get_atom_name(c, a), NULL);
    if (!r)
    {
        snprintf(out, size, "?");
        return;
    }
    int n = xcb_get_atom_name_name_length(r);
    snprintf(out, size, "%.*s", n, xcb_get_atom_name_name(r));
    free(r);
}

static const char *short_action(xcb_atom_t a, char *buffer, size_t size)
{
    if (a == 0)
        return "none";
    atom_name(a, buffer, size);
    if (strncmp(buffer, "XdndAction", 10) == 0)
    {
        memmove(buffer, buffer + 10, strlen(buffer + 10) + 1);
        for (char *p = buffer; *p; p++)
            if (*p >= 'A' && *p <= 'Z')
                *p = (char)(*p - 'A' + 'a');
    }
    return buffer;
}

static xcb_atom_t action_atom(const char *name)
{
    char full[64];
    snprintf(full, sizeof full, "XdndAction%c%s", name[0] - 'a' + 'A', name + 1);
    return atom(full);
}

static void print_escaped(const char *prefix, const char *type, const unsigned char *text, size_t length)
{
    printf("%s %s %zu ", prefix, type, length);
    for (size_t i = 0; i < length && i < 200; i++)
    {
        unsigned char ch = text[i];
        if (ch == '\n') printf("\\n");
        else if (ch == '\r') printf("\\r");
        else if (ch == '\\') printf("\\\\");
        else if (ch < 0x20) printf("\\x%02x", ch);
        else putchar(ch);
    }
    printf("\n");
}

static char *unescape(const char *text, size_t *length)
{
    char *out = malloc(strlen(text) + 1), *o = out;
    for (const char *p = text; *p; p++)
    {
        if (*p == '\\' && p[1] == 'n') { *o++ = '\n'; p++; }
        else if (*p == '\\' && p[1] == 'r') { *o++ = '\r'; p++; }
        else *o++ = *p;
    }
    *o = 0;
    *length = (size_t)(o - out);
    return out;
}

static void send_message(xcb_window_t to, const char *type, uint32_t d0, uint32_t d1, uint32_t d2, uint32_t d3, uint32_t d4)
{
    xcb_client_message_event_t e;
    memset(&e, 0, sizeof e);
    e.response_type = XCB_CLIENT_MESSAGE;
    e.format = 32;
    e.window = to;
    e.type = atom(type);
    e.data.data32[0] = d0;
    e.data.data32[1] = d1;
    e.data.data32[2] = d2;
    e.data.data32[3] = d3;
    e.data.data32[4] = d4;
    xcb_send_event(c, 0, to, 0, (const char *)&e);
    xcb_flush(c);
}

static void finish_read(void)
{
    char type_name[256];
    snprintf(type_name, sizeof type_name, "%s", accept_type);
    print_escaped("event data", type_name, incoming, incoming_length);
    free(incoming);
    incoming = NULL;
    incoming_length = 0;
    incoming_incr = 0;
    send_message(drag_source, "XdndFinished", window, 1, accept_action, 0, 0);
}

static void read_property(int deleting)
{
    xcb_get_property_reply_t *r = xcb_get_property_reply(c,
        xcb_get_property(c, 1, window, atom("PEER_DROP"), XCB_GET_PROPERTY_TYPE_ANY, 0, 0x1FFFFFFF), NULL);
    if (!r)
        return;
    int n = xcb_get_property_value_length(r);
    if (r->type == atom("INCR") && !deleting)
    {
        incoming_incr = 1;
        free(r);
        xcb_flush(c);
        return;
    }
    incoming = realloc(incoming, incoming_length + (size_t)n + 1);
    memcpy(incoming + incoming_length, xcb_get_property_value(r), (size_t)n);
    incoming_length += (size_t)n;
    free(r);
    xcb_flush(c);
    if (!incoming_incr || n == 0)
        finish_read();
}

static void on_client_message(xcb_client_message_event_t *e)
{
    char name[256], buffer[64];
    atom_name(e->type, name, sizeof name);
    if (strcmp(name, "XdndStatus") == 0)
    {
        printf("event status %u %s\n", e->data.data32[1] & 1, short_action(e->data.data32[4], buffer, sizeof buffer));
    }
    else if (strcmp(name, "XdndFinished") == 0)
    {
        printf("event finished %u %s\n", e->data.data32[1] & 1, short_action(e->data.data32[2], buffer, sizeof buffer));
    }
    else if (strcmp(name, "XdndEnter") == 0)
    {
        drag_source = e->data.data32[0];
        printf("event enter");
        if (e->data.data32[1] & 1)
        {
            xcb_get_property_reply_t *r = xcb_get_property_reply(c,
                xcb_get_property(c, 0, drag_source, atom("XdndTypeList"), XCB_ATOM_ATOM, 0, 1024), NULL);
            if (r)
            {
                xcb_atom_t *list = xcb_get_property_value(r);
                for (int i = 0; i < xcb_get_property_value_length(r) / 4; i++)
                {
                    atom_name(list[i], name, sizeof name);
                    printf(" %s", name);
                }
                free(r);
            }
        }
        else
        {
            for (int i = 2; i < 5; i++)
            {
                if (e->data.data32[i] == 0)
                    continue;
                atom_name(e->data.data32[i], name, sizeof name);
                printf(" %s", name);
            }
        }
        printf("\n");
    }
    else if (strcmp(name, "XdndPosition") == 0)
    {
        uint32_t p = e->data.data32[2];
        printf("event position %u %u %s\n", p >> 16, p & 0xFFFF, short_action(e->data.data32[4], buffer, sizeof buffer));
        int accepted = strcmp(accept_type, "-") != 0;
        send_message(e->data.data32[0], "XdndStatus", window, accepted ? 1 : 0, 0, 0, accepted ? accept_action : 0);
    }
    else if (strcmp(name, "XdndLeave") == 0)
    {
        printf("event leave\n");
    }
    else if (strcmp(name, "XdndDrop") == 0)
    {
        printf("event drop\n");
        drop_time = e->data.data32[2];
        if (strcmp(accept_type, "-") == 0)
        {
            send_message(e->data.data32[0], "XdndFinished", window, 0, 0, 0, 0);
            return;
        }
        xcb_convert_selection(c, window, atom("XdndSelection"), atom(accept_type), atom("PEER_DROP"), drop_time);
        xcb_flush(c);
    }
}

static void on_selection_request(xcb_selection_request_event_t *e)
{
    char name[256];
    atom_name(e->target, name, sizeof name);
    printf("event request %s\n", name);
    xcb_selection_notify_event_t n;
    memset(&n, 0, sizeof n);
    n.response_type = XCB_SELECTION_NOTIFY;
    n.time = e->time;
    n.requestor = e->requestor;
    n.selection = e->selection;
    n.target = e->target;
    n.property = XCB_NONE;
    if (direct_text && strcmp(name, "XdndDirectSave0") == 0)
    {
        // The target has put the file's address in the property that held its name.
        char answer = 'F';
        xcb_get_property_reply_t *r = xcb_get_property_reply(c,
            xcb_get_property(c, 0, window, e->target, XCB_GET_PROPERTY_TYPE_ANY, 0, 4096), NULL);
        char uri[4096] = "";
        if (r)
            snprintf(uri, sizeof uri, "%.*s", xcb_get_property_value_length(r), (char *)xcb_get_property_value(r));
        free(r);
        FILE *file = strcmp(direct_text, "-") != 0 && strncmp(uri, "file:///", 8) == 0 ? fopen(uri + 7, "w") : NULL;
        if (file)
        {
            fwrite(direct_text, 1, direct_length, file);
            fclose(file);
            answer = 'S';
        }
        xcb_change_property(c, XCB_PROP_MODE_REPLACE, e->requestor, e->property, e->target, 8, 1, &answer);
        n.property = e->property;
    }
    for (int i = 0; i < type_count && n.property == XCB_NONE; i++)
    {
        if (types[i] == e->target)
        {
            xcb_change_property(c, XCB_PROP_MODE_REPLACE, e->requestor, e->property, e->target, 8, (uint32_t)lengths[i], datas[i]);
            n.property = e->property;
        }
    }
    xcb_send_event(c, 0, e->requestor, 0, (const char *)&n);
    xcb_flush(c);
}

int main(void)
{
    setvbuf(stdout, NULL, _IOLBF, 0);
    c = xcb_connect(NULL, NULL);
    if (xcb_connection_has_error(c))
    {
        fprintf(stderr, "x11_dnd_peer: cannot connect\n");
        return 1;
    }
    screen = xcb_setup_roots_iterator(xcb_get_setup(c)).data;
    printf("ready\n");

    char line[8192];
    size_t filled = 0;
    struct pollfd fds[2] = { { 0, POLLIN, 0 }, { xcb_get_file_descriptor(c), POLLIN, 0 } };
    for (;;)
    {
        xcb_generic_event_t *ev;
        while ((ev = xcb_poll_for_event(c)) != NULL)
        {
            switch (ev->response_type & 0x7F)
            {
                case XCB_CLIENT_MESSAGE:
                    on_client_message((xcb_client_message_event_t *)ev);
                    break;
                case XCB_SELECTION_REQUEST:
                    on_selection_request((xcb_selection_request_event_t *)ev);
                    break;
                case XCB_SELECTION_NOTIFY:
                {
                    xcb_selection_notify_event_t *n = (xcb_selection_notify_event_t *)ev;
                    if (n->property == XCB_NONE)
                    {
                        printf("event data %s 0 (refused)\n", accept_type);
                        send_message(drag_source, "XdndFinished", window, 0, 0, 0, 0);
                    }
                    else
                    {
                        read_property(0);
                    }
                    break;
                }
                case XCB_PROPERTY_NOTIFY:
                {
                    xcb_property_notify_event_t *p = (xcb_property_notify_event_t *)ev;
                    if (incoming_incr && p->window == window && p->atom == atom("PEER_DROP") && p->state == XCB_PROPERTY_NEW_VALUE)
                        read_property(1);
                    break;
                }
            }
            free(ev);
        }
        xcb_flush(c);
        if (xcb_connection_has_error(c))
            return 1;
        if (poll(fds, 2, -1) < 0 && errno != EINTR)
            return 1;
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
                window = xcb_generate_id(c);
                uint32_t values[2] = { screen->white_pixel, XCB_EVENT_MASK_PROPERTY_CHANGE | XCB_EVENT_MASK_STRUCTURE_NOTIFY };
                xcb_create_window(c, XCB_COPY_FROM_PARENT, window, screen->root, 0, 0, (uint16_t)w, (uint16_t)h, 0,
                    XCB_WINDOW_CLASS_INPUT_OUTPUT, screen->root_visual, XCB_CW_BACK_PIXEL | XCB_CW_EVENT_MASK, values);
                const char *title = rest && *rest ? rest : "peer";
                xcb_change_property(c, XCB_PROP_MODE_REPLACE, window, XCB_ATOM_WM_NAME, XCB_ATOM_STRING, 8, (uint32_t)strlen(title), title);
                uint32_t version = 5;
                xcb_change_property(c, XCB_PROP_MODE_REPLACE, window, atom("XdndAware"), XCB_ATOM_ATOM, 32, 1, &version);
                xcb_map_window(c, window);
                xcb_flush(c);
                printf("event window %u\n", window);
            }
            else if ((strcmp(command, "offer") == 0 || strcmp(command, "big") == 0) && type_count < MAX_TYPES)
            {
                char *type = strtok_r(NULL, " ", &rest);
                types[type_count] = atom(type);
                if (strcmp(command, "big") == 0)
                {
                    size_t count = (size_t)atol(rest ? rest : "0");
                    datas[type_count] = malloc(count + 1);
                    memset(datas[type_count], 'x', count);
                    lengths[type_count] = count;
                }
                else
                {
                    datas[type_count] = unescape(rest ? rest : "", &lengths[type_count]);
                }
                type_count++;
            }
            else if (strcmp(command, "directsave") == 0 && type_count < MAX_TYPES)
            {
                snprintf(direct_name, sizeof direct_name, "%s", strtok_r(NULL, " ", &rest));
                direct_text = unescape(rest ? rest : "", &direct_length);
                types[type_count] = atom("XdndDirectSave0");
                datas[type_count] = calloc(1, 1);
                lengths[type_count] = 0;
                type_count++;
            }
            else if (strcmp(command, "enter") == 0)
            {
                xcb_window_t target = (xcb_window_t)strtoul(strtok_r(NULL, " ", &rest), NULL, 10);
                if (!window)
                {
                    window = xcb_generate_id(c);
                    xcb_create_window(c, XCB_COPY_FROM_PARENT, window, screen->root, -10, -10, 1, 1, 0,
                        XCB_WINDOW_CLASS_INPUT_ONLY, screen->root_visual, 0, NULL);
                }
                xcb_set_selection_owner(c, window, atom("XdndSelection"), XCB_CURRENT_TIME);
                if (direct_text)
                    xcb_change_property(c, XCB_PROP_MODE_REPLACE, window, atom("XdndDirectSave0"), atom("text/plain"), 8, (uint32_t)strlen(direct_name), direct_name);
                uint32_t more = type_count > 3 ? 1 : 0;
                if (more)
                    xcb_change_property(c, XCB_PROP_MODE_REPLACE, window, atom("XdndTypeList"), XCB_ATOM_ATOM, 32, (uint32_t)type_count, types);
                send_message(target, "XdndEnter", window, (5u << 24) | more,
                    type_count > 0 ? types[0] : 0, type_count > 1 ? types[1] : 0, type_count > 2 ? types[2] : 0);
            }
            else if (strcmp(command, "position") == 0)
            {
                xcb_window_t target = (xcb_window_t)strtoul(strtok_r(NULL, " ", &rest), NULL, 10);
                uint32_t x = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
                uint32_t y = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
                char *action = strtok_r(NULL, " ", &rest);
                send_message(target, "XdndPosition", window, 0, (x << 16) | y, XCB_CURRENT_TIME, action_atom(action));
            }
            else if (strcmp(command, "positions") == 0)
            {
                xcb_window_t target = (xcb_window_t)strtoul(strtok_r(NULL, " ", &rest), NULL, 10);
                uint32_t x = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
                uint32_t y = (uint32_t)atoi(strtok_r(NULL, " ", &rest));
                int n = atoi(strtok_r(NULL, " ", &rest));
                xcb_atom_t action = action_atom(strtok_r(NULL, " ", &rest));
                for (int i = 0; i < n; i++)
                    send_message(target, "XdndPosition", window, 0, ((x + (uint32_t)(i % 100)) << 16) | y, XCB_CURRENT_TIME, action);
            }
            else if (strcmp(command, "leave") == 0)
            {
                xcb_window_t target = (xcb_window_t)strtoul(strtok_r(NULL, " ", &rest), NULL, 10);
                send_message(target, "XdndLeave", window, 0, 0, 0, 0);
            }
            else if (strcmp(command, "drop") == 0)
            {
                xcb_window_t target = (xcb_window_t)strtoul(strtok_r(NULL, " ", &rest), NULL, 10);
                send_message(target, "XdndDrop", window, 0, XCB_CURRENT_TIME, 0, 0);
            }
            else if (strcmp(command, "accept") == 0)
            {
                snprintf(accept_type, sizeof accept_type, "%s", strtok_r(NULL, " ", &rest));
                accept_action = action_atom(strtok_r(NULL, " ", &rest));
            }
            else if (strcmp(command, "xsettings") == 0)
            {
                char *name = strtok_r(NULL, " ", &rest);
                set_xsettings(name, (uint32_t)atoi(strtok_r(NULL, " ", &rest)));
            }
            else if (strcmp(command, "sync") != 0)
            {
                ok = 0;
            }
            free(xcb_get_input_focus_reply(c, xcb_get_input_focus(c), NULL));
            printf(ok ? "ok\n" : "error\n");
        }
    }
    xcb_disconnect(c);
    return 0;
}
