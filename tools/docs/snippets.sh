#!/bin/sh
# Copies the code examples of the documentation from their sources into the pages, or checks that they agree.
#
#   sh tools/docs/snippets.sh            rewrite every snippet block under docs/ from the region it names
#   sh tools/docs/snippets.sh --check    fail, listing each page, if any block differs from its source
#
# A page names a region with <!-- snippet: path#name --> ... <!-- endsnippet -->; the sources mark regions with
# "// snippet: name" and "// endsnippet: name" (the shared extraction and formatting rules live in
# samples/Gallery/Gallery.Generators/CodeSnippets.cs, used by both Gallery and tests/Fuju.Docs.Tests/Snippets/SnippetSync.cs).
# Both forms run the one test that checks this (SnippetTests in tests/Fuju.Docs.Tests); rewriting sets
# FUJU_UPDATE_SNIPPETS=1 for it. The project's other tests, which run the examples, are not run here:
# dotnet test --project tests/Fuju.Docs.Tests runs everything.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
if [ "${1:-}" = "--check" ] || [ "${1:-}" = "check" ]; then
    unset FUJU_UPDATE_SNIPPETS || true
else
    export FUJU_UPDATE_SNIPPETS=1
fi
exec dotnet test --project "$root/tests/Fuju.Docs.Tests" --filter "FullyQualifiedName~Fuju.Docs.Tests.Snippets.SnippetTests"
