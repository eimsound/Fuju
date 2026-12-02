#!/bin/sh
# Installs naga-cli, the WGSL translator the web shaders are generated with, into tools/web/.tools (git-ignored).
# It is a build-time tool only: nothing of it reaches an application. The version is pinned here and in
# src/Fuju.Web/Graphics/Shaders.targets (FujuNagaVersion); --locked uses the crate's own lock file.
#
#   sh tools/web/install-naga.sh
#
# The build needs it only when a file in shaders/wgsl/web changes (Shaders.targets compares hashes).
set -eu
version=30.0.2
root=$(cd "$(dirname "$0")" && pwd)/.tools/naga-cli-$version
cargo install naga-cli --version "$version" --locked --root "$root"
"$root/bin/naga" --version
