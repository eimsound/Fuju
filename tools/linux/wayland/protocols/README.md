# Wayland protocol descriptions

Unmodified copies of the protocol XML that `tools/linux/wayland/generate.cs` turns into
`src/Fuju.Linux/Wayland/Protocols/Protocols.g.cs`. They are pinned here so that the generated code does not depend on
the machine it is generated on; update them by copying newer releases over them and running the generator.

| File | Release | sha256 |
|---|---|---|
| `wayland.xml` | wayland 1.26.0 | `cc860987e54f8d85c940e97fa1270c69b6e4ad31fbcf5a7f00107ce1157f5e07` |
| `xdg-shell.xml` (stable) | wayland-protocols 1.50 | `8cd3980d0783e1f55d12901ac51533204af71487cc4dc69ee00bb7096647d9de` |
| `xdg-decoration-unstable-v1.xml` | wayland-protocols 1.50 | `68753c4a85a28659e3aa1fe0f138329a8bf3dff0b4789f4663a2c7fedbfecf2f` |
| `viewporter.xml` (stable) | wayland-protocols 1.50 | `dcb12279a03746301fe490aaed4b38a403485a925abfce2ccfceb644e104fe71` |
| `fractional-scale-v1.xml` (staging) | wayland-protocols 1.50 | `42945a10487cebe2f16c2f0284f263957d78325748409bfa8bcada385b65f86a` |
| `cursor-shape-v1.xml` (staging) | wayland-protocols 1.50 | `bb57d91e53a79dadab7c612dab87c233393cee73673feefa7442cfbfdd9aed2f` |
| `text-input-unstable-v3.xml` | wayland-protocols 1.50 | `ea0548232f12abea2160955205b8537368485fa84955b00fddbada44c5fdd404` |
| `xdg-foreign-unstable-v2.xml` | wayland-protocols 1.50 | `625d83fbb068f48e69e739eafde507f10cdfe7480146f3ac10af9a2ddf551c80` |
| `ext-background-effect-v1.xml` (staging) | wayland-protocols 1.50 | `e463b7863c97d7be05489b52b15cd0b3a5d8290b51340f62023b47d03b4217e3` |
| `xdg-activation-v1.xml` (staging) | wayland-protocols 1.50 | `d8418be2d5738d50aff788bef1c7574f33f26659aa045447ff2ef9b78c58fe01` |
| `pointer-gestures-unstable-v1.xml` | wayland-protocols 1.50 | `9f7b6ad542f444001312113395b8de6f24e59d6f0c57c9b44f6c3c498ef004d7` |

The copies come from Fedora 45's `wayland-devel` and `wayland-protocols-devel` packages
(`/usr/share/wayland/wayland.xml`, `/usr/share/wayland-protocols/`), which ship the upstream files unchanged. The
licence of each is in its `<copyright>` element (MIT-style for all of them).

Only the core interfaces listed in the generator are generated, and their tables are not built from `wayland.xml`:
libwayland-client exports its own (`wl_surface_interface`, ...). `cursor-shape-v1.xml` refers to
`zwp_tablet_tool_v2` (tablet-v2), which is not generated; that one entry of its types table is NULL, which
libwayland accepts (the interface of an object argument is only checked when it is set) and which the table test
expects.

`ext-background-effect-v1.xml` and `pointer-gestures-unstable-v1.xml` were downloaded from the wayland-protocols 1.50 tag (`staging/ext-background-effect/`
on freedesktop.org's GitLab). Do not replace it with the 1.45 release, where the protocol first appeared: there
`capability.blur` has the value 0, which is useless in a bit field (fixed by merge request !424, released in 1.46).

`test/` holds copies of the protocols the Linux tests use to drive a compositor (`input-method-unstable-v2.xml`,
`virtual-keyboard-unstable-v1.xml`, `wlr-virtual-pointer-unstable-v1.xml`); `tests/Fuju.Linux.Tests/Windowing/Injector`
builds them into its injector. They are not generated into the platform.
