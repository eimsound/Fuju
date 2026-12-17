; Shipped analyzer releases
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

; A release header is a System.Version: preview N of a version is written with N as a fourth part
; (0.1.0-preview.1 is 0.1.0.1).

## Release 0.1.0.1

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
FUJU0001 | Fuju.Usage | Error | [State] property must be partial
FUJU0002 | Fuju.Usage | Error | [State] property must be declared in an Observable
FUJU0003 | Fuju.Usage | Error | [State] property must not be static
FUJU0004 | Fuju.Usage | Error | [State] property has unsupported accessors
FUJU0005 | Fuju.Usage | Error | Type containing a [State] property must be partial
FUJU0006 | Fuju.Usage | Error | [State] property already has an implementation
FUJU0010 | Fuju.Usage | Error | [Main] class must be a concrete App
FUJU0011 | Fuju.Usage | Error | More than one [Main] class
FUJU0012 | Fuju.Usage | Error | The target platform is not referenced
FUJU0013 | Fuju.Usage | Error | No entry point for the target
FUJU0014 | Fuju.Usage | Warning | The target platform is not complete
FUJU0015 | Fuju.Usage | Warning | [Main] in a project that is not an application
FUJU0016 | Fuju.Usage | Error | The platform cannot be created
FUJU0020 | Fuju.Usage | Error | [Modifier] method has an unsupported shape
FUJU0021 | Fuju.Usage | Error | Class containing a [Modifier] method must be partial
FUJU0022 | Fuju.Usage | Warning | Modifier form already written by hand
FUJU0100 | Fuju.Correctness | Warning | Delegate-typed node member shares a name with a modifier
FUJU0101 | Fuju.Correctness | Warning | State property accessors are not the canonical pair
FUJU0102 | Fuju.Correctness | Warning | State accessor passes a field that is not its own
FUJU0103 | Fuju.Correctness | Warning | Tracked state is read once instead of tracked
FUJU0104 | Fuju.Correctness | Warning | Build() decides from tracked state
FUJU0105 | Fuju.Correctness | Warning | Build() writes tracked state
FUJU0106 | Fuju.Correctness | Warning | Dynamic block is a simple condition
FUJU0107 | Fuju.Correctness | Warning | Transition of a property that cannot animate
FUJU0108 | Fuju.Correctness | Warning | Cleanup that encloses an await in a component
FUJU0200 | Fuju.NativeAot | Warning | Record struct in a framework assembly
FUJU0201 | Fuju.NativeAot | Warning | Range slicing an array in a framework assembly
FUJU0202 | Fuju.NativeAot | Warning | Native import that binds lazily in a framework assembly
FUJU0203 | Fuju.NativeAot | Warning | Delegate over a tuple that holds a reference in a framework assembly
FUJU0204 | Fuju.NativeAot | Warning | Enum compared through EqualityComparer in a framework assembly
FUJU0205 | Fuju.NativeAot | Warning | Delegate over an enum or a time value in a framework assembly
FUJU0206 | Fuju.NativeAot | Warning | Generic argument check over a non-primitive type in a framework assembly
FUJU0300 | Fuju.Api | Warning | Public type shares its name with an implicitly imported type
FUJU0301 | Fuju.Api | Warning | Public type shares its name with another of Fuju's public types
FUJU0400 | Fuju.Design | Warning | Design value without a stated source

## Release 0.1.0.11

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
FUJU0017 | Fuju.Usage | Error | More than one platform registered for the target
FUJU0018 | Fuju.Usage | Error | The platform registration is invalid

## Release 0.1.0.17

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
FUJU0500 | Fuju.Correctness | Warning | Allocations read from the thread's counter in a test

## Release 0.1.0.20

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
FUJU0030 | Fuju.Usage | Error | Invalid translation table
FUJU0031 | Fuju.Usage | Warning | Translation is missing
FUJU0032 | Fuju.Usage | Warning | Language omitted from the control translations

### Removed Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
FUJU0108 | Fuju.Correctness | Warning | Cleanup that encloses an await in a component
