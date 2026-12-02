#!/bin/sh
# Writes the API reference (docs/reference) from the compiled assemblies, or checks that it is current.
#
#   sh tools/docs/api-reference.sh            rewrite docs/reference
#   sh tools/docs/api-reference.sh --check    fail, listing each page, if any page differs from the assemblies
#
# The generator is tools/docs/ApiReference.cs; it runs inside the test ApiReferenceTests of tests/Fuju.Docs.Tests,
# which builds the assemblies first. Rewriting sets FUJU_UPDATE_API_REFERENCE=1 for that test.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
if [ "${1:-}" = "--check" ] || [ "${1:-}" = "check" ]; then
    unset FUJU_UPDATE_API_REFERENCE || true
else
    export FUJU_UPDATE_API_REFERENCE=1
fi
exec dotnet test --project "$root/tests/Fuju.Docs.Tests" --filter "FullyQualifiedName~Fuju.Docs.Tests.Reference.ApiReferenceTests"
