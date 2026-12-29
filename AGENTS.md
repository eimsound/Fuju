# Working on Fuju

Fuju is a C# UI framework: Native AOT, its own windows and drawing, the Fluent look, on macOS, Windows, Linux, iOS,
Android and the web. These are the owner's rules for anyone, agent or person, who changes it. Where a
rule answers a question, act on it instead of asking.

## What belongs in the repository

The repository holds what the product needs to be **built, shipped, and verified at every release by public CI**.
Everything else is **development activity**: do it, use what it tells you, leave nothing of it behind.

- **Checking something once is development activity.** A measurement, an experiment, a probe, a click-through, a
  capture of a system's values: run it from a scratch directory outside the repository, put its conclusion where it
  belongs (the code, a test, the guide), and delete the instrument and its output.
- **A test earns its place as a regression guard**: it can fail because of a later change somewhere else in the
  product. A check that could only fail when its own subject is edited did its work the first time it passed.
  The suite holds regression guards only; add only regression guards, and remove obsolete tests rather than
  skipping them (CI fails when any test is skipped).
- **One guard per mechanism.** A mechanism (retained replay, focus traversal, a steady frame that allocates nothing,
  mirroring, a theme change) is guarded once, where it lives, by the case that exercises it most. A control, a system,
  a renderer or a theme that uses the mechanism adds tests only for what is its own.
- **Upstream's behaviour is upstream's to test.** Fuju's tests exercise Fuju's code. What a library or a system API
  returns for an input (wgpu, HarfRust, resvg, AccessKit, DirectWrite, Core Text, a system decoder) is tested only
  where a defect was found in it: the test then guards what Fuju does about the defect, for as long as the defect
  exists.
- **How a thing looks is verified once, by looking.** Renderers differ in their pixels, and each is right when the
  result looks right: nothing missing, no wrong colour. That is checked when a renderer or a primitive is written, as
  development activity; the suite holds no test of pixel values against a reference image or between renderers.
- **CI is the environment.** A script, a path or a setting that only works on one person's machines (a host name, a
  user directory, a desktop session, containers driven from a laptop) is that person's tool; keep it outside the
  repository.
- **Add things when they are needed.** A tool, an option or a fallback kept for a need that has not appeared is
  removed.
- **Clean up after yourself** on every machine you touch: scratch copies, test applications, registry keys, volumes,
  branches, worktrees.

## Verifying a change

- **Build warm, test narrow, test once.** Work in the one checkout so builds stay incremental; build only the project
  you are editing; never clean. At the end of the work run the tests you added plus the few existing ones the change
  could break, filtered, once; if one fails, fix it and re-run that one. Whole suites and Native AOT publishes are run
  at milestones, when the coordinator of the work decides, and when a check needs the published form.
- **Drive what can be driven.** Before calling behaviour done, exercise it for real where a tool can: press the
  controls through the accessibility interface or UI Automation, read the result back, put a real host or service in
  a throwaway container instead of trusting a stand-in you wrote. This has found real defects every time. It is
  development activity: none of it is committed.
- **Report missing automated checks only.** Name a relevant test that could not run and why. Leave visual checks
  and checks requiring physical hardware out of reports and task lists unless the owner requests them.
- **Trust a result once.** A run that passed is not repeated by the next person to look at the same code.

## Behaviour on each system

Fuju is published to each system as that system's kind of application; it is not identical everywhere.

- **A feature a system has is supported on that system and behaves as the system's own does**: its menus dismiss,
  track and theme the way that system's menus do, an application's lifetime follows the system's convention. Leave
  native behaviour as it is, and leave Fuju's drawn controls behaving as the Fluent controls they follow.
- **On a system without the feature, the same call does nothing and reports no error**, and the application can ask
  whether it is supported. Where doing nothing would leave the user with a dead gesture, Fuju's drawn equivalent takes
  its place.
- **The interface is described once** (one menu description, one notification, one icon) and each system shows it.
- **Probe for a capability, not a version.** Older systems lose features quietly and keep starting.
- **When a feature needs a companion to be usable** (a tray icon needs a way to bring the window back), add the
  companion in the same work and say so in the report.

## An application is its author's

Whatever the system or the user sees of an application built with Fuju carries the application's own declared name
and identifier: window and menu titles, notification and tray identity, registry keys, data and cache directories.
Fuju's name appears in none of them.

**Correct by default.** A default may cost bytes; it may not make ordinary code wrong (local time, text, input) to
save them. Size is won by leaving out what is unused, and an application that does not use a feature carries none of
it.

**What enters the core.** A capability enters the core when comparable frameworks provide it as their own, or when
an application cannot build it from the public API and the native handles. It is added as a general capability, on
every system that has it, in the same work. What an application does with a capability stays in the application.

## Writing

- **Documents and comments say what the software does now**, and why where the reason is not obvious. A boundary is
  stated as behaviour ("On Linux the call does nothing"). What is planned lives in one roadmap; how something was
  found, measured or decided, and by whom and when, lives nowhere in the repository.
- **English** in code, comments, documents and commit messages.
- **Commits** go to `main`, small and logical, one line each: an imperative sentence, capitalised, without a full
  stop, prefix or tag, saying what changed and why where that is not obvious.

## Working with the owner

- **Find the principle behind an instruction and apply it everywhere it reaches**, in the same piece of work. One
  example from the owner stands for its whole class.
- **Decide and proceed.** Bring the owner what is theirs to decide (what the product promises, what becomes public,
  what is deleted for good) with a recommendation, and carry on with everything that does not depend on the answer.
- **Say so when the owner's instruction conflicts with a principle of theirs**; agreeing with a mistake costs more
  than the correction.
- **Report plainly and briefly.** Give the conclusion first, then the changes and the results of relevant checks.

## Where to look

- `docs/contributing.md`: building and testing on each system, adding a control or a renderer primitive.
- `docs/architecture.md`, "Coding rules": the rules the build enforces and those reviewers check.
- `docs/guide/`: what the product does, page by page; every example in it is compiled and run by a test.
- `docs/skills/fuju-ui/`: building a design, a control or a restyle on the core; follow it when writing or changing a
  control, a design or its tokens and styles.
- `docs/skills/fuju-testing/`: writing an application's tests with `Fuju.Testing` (mount, act by test identifier or
  intent, `Expect`, `Audit`); follow it when writing tests in that form, and keep it true when changing
  `Fuju.Testing`'s expectations, actions or finding.
- `docs/skills/fuju-platform-package/`: building a platform package outside this repository (a sink platform such as a
  DOM one, its packaging and release); keep it true when changing the platform contracts, `IPaintSink`, native text
  fields, `PlatformEntry` or the `FujuPlatformPackage` properties.
