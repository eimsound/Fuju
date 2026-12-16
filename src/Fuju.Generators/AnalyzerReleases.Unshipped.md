; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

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
