#!/bin/sh
# Prints the test filter of a test project's classes that hold code only a Debug build compiles (#if DEBUG), which
# the Native AOT test executables, published in Release, do not run. A class is named after its file.
#
#   dotnet run --project tests/Fuju.Tests -- --filter "$(sh tests/debug-only.sh tests/Fuju.Tests)"
set -eu
grep -rl --include='*.cs' '^#if DEBUG' "${1:?usage: debug-only.sh <test project directory>}" \
    | sed 's:.*/::; s:\.cs$::; s:.*:FullyQualifiedName~.&.:' | sort | paste -sd'|' -
