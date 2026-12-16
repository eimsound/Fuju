# Roadmap

What is planned and not built. Everything else Fuju does is in [the guide](docs/guide/README.md).

## Components

The core carries the controls an application of any kind needs. Larger and more specialised components come as
separate packages, one per component, kept together in one extensions repository beside the core, so that an
application references only the ones it uses. A component gets a repository of its own only where it must: one that
builds a native engine.

The components written and those planned are listed in the extensions repository,
[Fuju.Toolkit](https://github.com/eimsound/Fuju.Toolkit), which keeps its own plan.

## Localisation

- **Translating an application.** String tables generated at compile time, strongly typed and without reflection,
  switched at run time, and reaching the controls' own strings (`ControlStrings`) as well as the application's.
  Today translating the interface is the application's work.
- **Dates and times in the user's language.** The calendar, date and time pickers show English month names and
  AM/PM; they are to take the names and formats from the culture, with the rest of the localisation work.
