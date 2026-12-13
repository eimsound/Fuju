#!/bin/sh
# Reports how the sources fetch.sh pins stand against their upstream, so that no pin and no patch is forgotten: for
# each source, the releases after the pinned one and how long it has been pinned; for each patch, whether it applies to
# the newest release; for each change a patch makes, whether its "Drop when" condition holds there (patches/README.md,
# "Drop check"). It changes nothing.
#
#   sh native/upstream.sh [OUTDIR]
#
# Prints the report as Markdown. With OUTDIR, and only when something needs a person, it also writes OUTDIR/title, a
# line naming the sources to deal with, and OUTDIR/findings, the report's list of what needs a person (which changes
# only when upstream or the pins do). .github/workflows/upstream.yml runs it every week and keeps one issue in step
# with it.
#
# It fails, rather than report less, when it cannot do its work: an upstream it cannot reach or read; a source line of
# fetch.sh, a patch in patches/ or a row of patches/README.md it cannot account for (each pin must be fetched with
# git_source or crate_source, each patch applied by fetch.sh and described by at least one row, each row's Drop check
# well formed); a drop check that already holds at the pinned release; or a repository without its history, from which
# each pin is dated. Needs git, curl and jq.
set -eu

here=$(cd "$(dirname "$0")" && pwd)
fetch=$here/fetch.sh
out=${1:-}
agent=fuju-native-upstream-check

die() { echo "upstream.sh: $*" >&2; exit 1; }

for tool in git curl jq; do command -v "$tool" >/dev/null || die "needs $tool"; done
[ "$(git -C "$here" rev-parse --is-shallow-repository 2>/dev/null)" = false ] \
    || die "needs the repository with its history, from which each pin is dated (git fetch --unshallow)"
if [ -n "$out" ]; then mkdir -p "$out" && rm -f "$out/title" "$out/findings"; fi

work=$(mktemp -d "${TMPDIR:-/tmp}/fuju-upstream.XXXXXX")
trap 'rm -rf "$work"' EXIT
trap 'exit 1' HUP INT TERM
now=$(date +%s)
export GIT_TERMINAL_PROMPT=0 GIT_CONFIG_COUNT=2 GIT_CONFIG_KEY_0=core.autocrlf GIT_CONFIG_VALUE_0=false \
    GIT_CONFIG_KEY_1=advice.detachedHead GIT_CONFIG_VALUE_1=false

days() { echo $(( (now - $1) / 86400 )); }
plural() { if [ "$1" = 1 ]; then echo "$1 $2"; else echo "$1 ${2}s"; fi; }

# --- What fetch.sh pins and patches, and what patches/README.md says of each patch -------------------------------

# Each source: a "set -- $VAR; git_source "$@"" or "crate_source" line, as "git VAR" or "crate VAR".
grep '^set -- \$' "$fetch" > "$work/calls" || die "fetch.sh fetches no source"
# shellcheck disable=SC2016 # a pattern, not an expansion
source_line='^set -- \$([A-Z][A-Z0-9_]*); (git|crate)_source "\$@"$'
if grep -vE "$source_line" "$work/calls" > "$work/unknown"; then
    die "fetch.sh fetches a source in a way this script does not check: $(head -n 1 "$work/unknown")"
fi
sed -nE "s/$source_line/\\2 \\1/p" "$work/calls" > "$work/sources"
# Every pin record (a quoted value of several fields) is one of them.
grep -oE '^[A-Z][A-Z0-9_]*="[^"]* [^"]*"$' "$fetch" | sed 's/=.*//' | while read -r var; do
    grep -q " $var\$" "$work/sources" || die "fetch.sh pins $var but fetches it with neither git_source nor crate_source"
done

# Each patch: a "patch_source "$tp/<dir>" "$here/patches/<file>"" line, as "<dir> <file>".
grep '^patch_source ' "$fetch" > "$work/patch-calls" || die "fetch.sh applies no patch"
# shellcheck disable=SC2016 # a pattern, not an expansion
patch_line='^patch_source "\$tp/([^"]+)" "\$here/patches/([^"/]+\.patch)"$'
if grep -vE "$patch_line" "$work/patch-calls" > "$work/unknown"; then
    die "fetch.sh applies a patch in a way this script does not check: $(head -n 1 "$work/unknown")"
fi
sed -nE "s|$patch_line|\\1 \\2|p" "$work/patch-calls" > "$work/patches"
for file in "$here"/patches/*.patch; do
    grep -q " $(basename "$file")\$" "$work/patches" || die "fetch.sh does not apply patches/$(basename "$file")"
done

# The table of patches/README.md, one line per row: patch, part, Drop when, Drop check (tab-separated).
awk '
function trim(s) { gsub(/^[ \t]+|[ \t]+$/, "", s); return s }
function fail(message) { print "upstream.sh: patches/README.md: " message > "/dev/stderr"; failed = 1; exit 1 }
BEGIN { FS = "|" }
!table && /^\| *Patch *\|/ {
    for (i = 2; i < NF; i++) col[trim($i)] = i
    if (!col["Patch"] || !col["Drop when"] || !col["Drop check"]) fail("the table has no Patch, Drop when or Drop check column")
    width = NF; table = 1; next
}
table && /^\|[-| :]+\|$/ { next }
table && /^\|/ {
    if (NF != width) fail("a row whose cells are not the header'\''s (a \"|\" in a cell?): " $0)
    patch = trim($(col["Patch"]))
    if (!match(patch, /^`[^`]+\.patch`/)) fail("a row whose Patch cell does not start with the patch file: " $0)
    name = substr(patch, 2, RLENGTH - 2); part = trim(substr(patch, RLENGTH + 1)); sub(/^:[ \t]*/, "", part)
    when = trim($(col["Drop when"])); check = trim($(col["Drop check"]))
    if (when == "" || check == "") fail("a row without its Drop when or Drop check: " $0)
    printf "%s\t%s\t%s\t%s\n", name, part, when, check; rows++
    next
}
table { exit }
END { if (!failed && !rows) fail("no table of patches") }
' "$here/patches/README.md" > "$work/rows"
tab=$(printf '\t')
cut -f 1 "$work/rows" | sort -u > "$work/described"
for file in "$here"/patches/*.patch; do
    grep -qxF "$(basename "$file")" "$work/described" || die "patches/README.md has no row for patches/$(basename "$file")"
done
while read -r file; do
    [ -f "$here/patches/$file" ] || die "patches/README.md describes patches/$file, which does not exist"
done < "$work/described"

# --- Drop checks ---------------------------------------------------------------------------------------------------

# terms CHECK: the backquoted terms of a Drop check cell, one per line; nothing for "by hand".
terms() {
    [ "$1" = "by hand" ] && return 0
    printf '%s\n' "$1" | awk -F'`' 'NF % 2 == 0 { exit 1 } { for (i = 1; i <= NF; i++) if (i % 2 == 0) print $i; else if ($i !~ /^[ \t]*$/) exit 1 }' \
        || die "patches/README.md: \"$1\" is not a Drop check: backquoted terms, or \"by hand\""
}

# lists_rlib MANIFEST: whether the [lib] of a Cargo manifest builds an rlib (no crate-type is Cargo's default, lib).
lists_rlib() {
    awk '
    { sub(/#.*/, "") }
    /^[ \t]*\[/ && !collecting { lib = ($0 ~ /^[ \t]*\[lib\][ \t]*$/); if ($0 ~ /^[ \t]*\[package\][ \t]*$/) package = 1; next }
    lib && !collecting && /^[ \t]*crate-type[ \t]*=/ { collecting = 1; found = 1 }
    collecting { value = value $0; if ($0 ~ /\]/) collecting = 0 }
    END { if (!package) exit 2; if (!found) exit 0; exit (value ~ /"r?lib"/) ? 0 : 1 }
    ' "$1"
}

# term TREE KIND TERM: whether TERM holds in the checked-out TREE of a source of KIND: yes, no, or "unknown <why>".
term() {
    t_tree=$1 t_kind=$2 verb=${3%% *} rest=${3#* }
    [ "$rest" != "$3" ] || die "patches/README.md: \"$3\" has no argument"
    case $verb in
    rlib)
        [ -f "$t_tree/$rest" ] || { echo "unknown $rest is gone"; return 0; }
        status=0; lists_rlib "$t_tree/$rest" || status=$?
        case $status in 0) echo yes ;; 1) echo no ;; *) echo "unknown $rest has no [package]" ;; esac ;;
    has)
        path=${rest%% *} pattern=${rest#* }
        [ "$pattern" != "$rest" ] || die "patches/README.md: \"$3\" has no pattern"
        [ -f "$t_tree/$path" ] || { echo "unknown $path is gone"; return 0; }
        if grep -Eq -e "$pattern" "$t_tree/$path"; then echo yes; else echo no; fi ;;
    contains)
        [ "$t_kind" = git ] || die "patches/README.md: \"$3\": contains needs a git source"
        git -C "$t_tree" rev-parse -q --verify "$rest^{commit}" >/dev/null || die "patches/README.md: \"$3\": no such commit upstream"
        if git -C "$t_tree" merge-base --is-ancestor "$rest" HEAD; then echo yes; else echo no; fi ;;
    *) die "patches/README.md: \"$3\": no check named $verb (rlib, has, contains)" ;;
    esac
}

# holds TREE KIND CHECK: yes when every term holds, no when one does not, "unknown <why>" otherwise; "hand" for "by hand".
holds() {
    [ "$3" = "by hand" ] && { echo hand; return 0; }
    terms "$3" > "$work/terms"
    [ -s "$work/terms" ] || die "patches/README.md: \"$3\" has no term"
    verdict=yes
    while IFS= read -r t <&4; do
        result=$(term "$1" "$2" "$t")
        case $result in no) verdict=no ;; unknown*) [ "$verdict" = no ] || verdict=$result ;; esac
    done 4< "$work/terms"
    echo "$verdict"
}

# --- Patches on a release ------------------------------------------------------------------------------------------

# patch_state TREE PATCH: one "<state> <path>" line per file the patch changes, as it would apply to TREE.
patch_state() {
    rm -rf "$work/parts" && mkdir "$work/parts"
    awk -v d="$work/parts" '/^diff --git / { if (f) close(f); n++; f = sprintf("%s/%03d", d, n) } n { print > f }' "$2"
    for part in "$work/parts"/*; do
        path=$(sed -n '1s|^diff --git a/.* b/||p' "$part")
        if grep -q '^--- /dev/null$' "$part"; then
            if [ -e "$1/$path" ]; then echo "exists $path"; else echo "adds $path"; fi
        elif [ ! -f "$1/$path" ]; then echo "gone $path"
        elif (cd "$1" && git apply --check "$part") 2>/dev/null; then echo "applies $path"
        elif (cd "$1" && git apply --check -C1 "$part") 2>/dev/null; then echo "shifted $path"
        elif (cd "$1" && git apply --check --reverse "$part") 2>/dev/null; then echo "upstream $path"
        else echo "conflicts $path"
        fi
    done
}

state_words() {
    case $1 in
    applies) echo "applies" ;;
    adds) echo "adds it" ;;
    shifted) echo "applies only with less context (the lines around it changed)" ;;
    upstream) echo "is already upstream's" ;;
    gone) echo "is gone upstream (the files moved)" ;;
    exists) echo "would add it, but upstream has it now" ;;
    *) echo "conflicts" ;;
    esac
}

# --- Fetching a release --------------------------------------------------------------------------------------------

sha256() { if command -v shasum >/dev/null; then shasum -a 256 "$1"; else sha256sum "$1"; fi | cut -d ' ' -f 1; }

# crate NAME VERSION SHA256: the published .crate extracted into $work/crates/NAME-VERSION, checked against SHA256.
crate() {
    crate_dir=$work/crates/$1-$2
    [ -d "$crate_dir" ] && return 0
    mkdir -p "$work/crates"
    curl -sSfL -A "$agent" -o "$crate_dir.crate" "https://static.crates.io/crates/$1/$1-$2.crate" || die "cannot download $1 $2"
    [ "$(sha256 "$crate_dir.crate")" = "$3" ] || die "$1 $2: the .crate's sha256 is not crates.io's ($3)"
    tar -xzf "$crate_dir.crate" -C "$work/crates" && rm "$crate_dir.crate"
    [ -d "$crate_dir" ] || die "$1 $2: the .crate holds no $1-$2/"
    # A repository of its own, so that git apply resolves paths in it and nowhere else.
    git -C "$crate_dir" init -q
}

# --- Each source ---------------------------------------------------------------------------------------------------

: > "$work/needs"
: > "$work/title"
: > "$work/claimed"
{
    echo "## Sources"
} > "$work/sections"

while read -r kind var <&3; do
    value=$(sed -n "s/^$var=\"\\(.*\\)\"\$/\\1/p" "$fetch")
    [ "$(printf '%s\n' "$value" | wc -l)" -eq 1 ] && [ -n "$value" ] || die "fetch.sh: $var is not set exactly once"
    # shellcheck disable=SC2086 # the fields of the pin
    set -- $value
    name=$1
    notes=
    alerts=$work/alerts; : > "$alerts"   # lines of what needs a person about this source
    info=$work/info; : > "$info"         # lines of the source's section

    # When this repository pinned it: the newest commit that changed the pin's line.
    since=$(git -C "$here" log -1 --format='%cs %ct' -S"$value" -- fetch.sh)
    if [ -n "$since" ]; then pinned_here="pinned here since ${since% *} ($(plural "$(days "${since#* }")" day))"
    else pinned_here="pinned here by a change not committed yet"
    fi

    case $kind in
    git)
        [ $# -eq 4 ] || die "fetch.sh: $var is not \"name url tag commit\""
        url=$2 tag=$3 commit=$4
        echo "$commit" | grep -qxE '[0-9a-f]{40}' || die "fetch.sh: $var's commit is not a full commit id"
        tree=$work/git/$name
        git clone -q --filter=blob:none --no-checkout "$url" "$tree" || die "cannot clone $url"
        # Releases are tags of the pinned tag's form: its prefix and dotted numbers (v29.0.1.1, 0.23.2).
        prefix=$(printf '%s' "$tag" | sed 's/[0-9].*//')
        form="^${prefix}[0-9]+(\\.[0-9]+)*\$"
        echo "$tag" | grep -qE "$form" || die "fetch.sh: $var's tag $tag is not of the form ${prefix}1.2.3"
        git -C "$tree" tag -l | { grep -E "$form" || true; } | sort -uV > "$work/releases"
        [ -s "$work/releases" ] || die "$url has no release tags of the form ${prefix}1.2.3"
        if ! grep -qxF "$tag" "$work/releases"; then
            echo "The pinned tag $tag is gone upstream: fetch.sh can no longer fetch it." >> "$alerts"
        elif [ "$(git -C "$tree" rev-parse "refs/tags/$tag^{commit}")" != "$commit" ]; then
            echo "The pinned tag $tag now points at $(git -C "$tree" rev-parse --short=12 "refs/tags/$tag^{commit}"), not the pinned $(printf '%.12s' "$commit"): fetch.sh refuses it." >> "$alerts"
        fi
        git -C "$tree" cat-file -e "$commit^{commit}" 2>/dev/null || die "$url no longer has the pinned commit $commit"
        pinned=$tag
        released() { git -C "$tree" log -1 --format='%cs %ct' "$1^{commit}"; }
        pinned_date=$(released "$commit")
        git -C "$tree" checkout -q "$commit" || die "cannot check out $name $tag"
        pinned_tree=$tree
        echo "- Pinned: $tag (\`$(printf '%.12s' "$commit")\`), released ${pinned_date% *}; $pinned_here." >> "$info"
        ;;
    crate)
        [ $# -eq 3 ] || die "fetch.sh: $var is not \"name version sha256\""
        version=$2 sum=$3
        json=$work/$name.json
        curl -sSf -A "$agent" -o "$json" "https://crates.io/api/v1/crates/$name/versions" || die "crates.io: cannot list $name's versions"
        jq -e '(.versions | type == "array" and length > 0) and .meta.next_page == null and .meta.total == (.versions | length)' "$json" >/dev/null \
            || die "crates.io: the versions of $name are not a single complete list"
        entry=$(jq -r --arg v "$version" '.versions[] | select(.num == $v) | "\(.checksum) \(.yanked)"' "$json")
        [ -n "$entry" ] || die "crates.io does not list $name $version"
        [ "${entry% *}" = "$sum" ] || die "crates.io's sha256 of $name $version is ${entry% *}, not the pinned $sum"
        [ "${entry#* }" = false ] || echo "The pinned $version is yanked." >> "$alerts"
        jq -r '.versions[] | select(.yanked | not) | .num | select(test("^[0-9]+\\.[0-9]+\\.[0-9]+$"))' "$json" | sort -uV > "$work/all"
        printf '%s\n' "$version" | grep -qE '^[0-9]+\.[0-9]+\.[0-9]+$' || die "fetch.sh: $var's version $version is not of the form 1.2.3"
        # A crate that Cargo.toml's [patch.crates-io] puts in place of the crates.io copy is the version Cargo.lock
        # holds, chosen by the crates that depend on it: only a semver-compatible release can be taken on its own.
        follower=$(awk -v n="$name" '/^\[/ { patch = ($0 == "[patch.crates-io]") } patch && $1 == n { print "yes" }' "$here/Cargo.toml")
        case $version in 0.*) series=$(echo "$version" | cut -d . -f 1-2). ;; *) series=${version%%.*}. ;; esac
        if [ -n "$follower" ]; then
            awk -v s="$series" 'index($0, s) == 1' "$work/all" > "$work/releases"
        else
            cp "$work/all" "$work/releases"
        fi
        pinned=$version
        released() { jq -r --arg v "$1" '.versions[] | select(.num == $v) | .created_at | "\(.[0:10]) \(sub("\\.[0-9]+Z$"; "Z") | fromdateiso8601)"' "$json"; }
        pinned_date=$(released "$version")
        crate "$name" "$version" "$sum"
        pinned_tree=$work/crates/$name-$version
        echo "- Pinned: $version (crates.io, sha256 \`$(printf '%.12s' "$sum")\`), released ${pinned_date% *}; $pinned_here." >> "$info"
        ;;
    esac

    # The releases after the pinned one, and the newest.
    { echo "$pinned"; cat "$work/releases"; } | sort -uV | awk -v p="$pinned" 'after; $0 == p { after = 1 }' > "$work/newer"
    behind=$(wc -l < "$work/newer" | tr -d ' ')
    latest=$(tail -n 1 "$work/releases")
    if [ "$behind" -gt 0 ]; then
        latest=$(tail -n 1 "$work/newer")
        first=$(released "$(head -n 1 "$work/newer")")
        latest_date=$(released "$latest")
        echo "- Upstream: $latest, released ${latest_date% *}; $(plural "$behind" release) after the pinned one, the first of them $(plural "$(days "${first#* }")" day) old ($(tr '\n' ' ' < "$work/newer" | sed 's/ $//; s/ /, /g'))." >> "$info"
        echo "$latest is out, $(plural "$behind" release) after the pinned $pinned." >> "$alerts"
        title="$name $latest"
    else
        echo "- Upstream: the pinned release is the newest." >> "$info"
        title=$name
    fi
    later=
    if [ "$kind" = crate ] && [ -n "$follower" ]; then
        newest=$(tail -n 1 "$work/all")
        if [ "$newest" != "$(tail -n 1 "$work/releases")" ]; then
            later=$newest
            echo "- Later series (newest $later) are not counted: \`Cargo.toml\` puts this crate in place of the crates.io copy at the version \`Cargo.lock\` holds, so a later series comes with the crates that depend on it, not on its own. The patch and its drop checks are looked at on $later as well." >> "$info"
        fi
    fi

    # Its patches (the patch_source lines whose directory is this source's) and their rows.
    case $kind in git) dir=$name ;; crate) dir=$name-$version ;; esac
    awk -v d="$dir" '$1 == d { print $2 }' "$work/patches" > "$work/mine"
    [ -s "$work/mine" ] || die "fetch.sh applies no patch to $dir ($var): a source is pinned to be patched"
    cat "$work/mine" >> "$work/claimed"
    awk -F "$tab" 'NR == FNR { mine[$1] = 1; next } $1 in mine' "$work/mine" "$work/rows" > "$work/my-rows"

    # A drop check that holds at the pinned release cannot tell when its change can go: it is wrong.
    while IFS="$tab" read -r patch part when check <&5; do
        verdict=$(holds "$pinned_tree" "$kind" "$check")
        [ "$verdict" = no ] || [ "$verdict" = hand ] \
            || die "patches/README.md: the Drop check of $patch ($part), $check, gives \"$verdict\" at the pinned $pinned"
    done 5< "$work/my-rows"

    # The release the patches and the drop checks are looked at on: the newest.
    target_tree=$pinned_tree
    if [ "$behind" -gt 0 ]; then
        case $kind in
        git)
            git -C "$tree" checkout -q "refs/tags/$latest" || die "cannot check out $name $latest" ;;
        crate)
            latest_sum=$(jq -r --arg v "$latest" '.versions[] | select(.num == $v) | .checksum' "$json")
            crate "$name" "$latest" "$latest_sum"
            target_tree=$work/crates/$name-$latest ;;
        esac
        while read -r patch <&4; do
            patch_state "$target_tree" "$here/patches/$patch" > "$work/state"
            if grep -qE '^(conflicts|gone|exists) ' "$work/state"; then
                patch_note="patch conflicts"
            elif grep -qvE '^(applies|adds) ' "$work/state"; then
                patch_note="patch to refresh"
            else
                patch_note=
            fi
            if [ -n "$patch_note" ]; then
                states=$(while read -r state path; do printf '%s %s; ' "\`$path\`" "$(state_words "$state")"; done < "$work/state" | sed 's/; $//')
                echo "- \`$patch\` on $latest: $states." >> "$info"
                echo "\`$patch\` does not apply cleanly to $latest: $states." >> "$alerts"
                notes="$notes${notes:+, }$patch_note"
            else
                echo "- \`$patch\` on $latest: applies cleanly." >> "$info"
                echo "\`$patch\` applies cleanly to $latest." >> "$alerts"
            fi
        done 4< "$work/mine"
    fi

    can_go=0
    while IFS="$tab" read -r patch part when check <&5; do
        label="\`$patch\`${part:+ ($part)}"
        verdict=$(holds "$target_tree" "$kind" "$check")
        case $verdict in
        yes)
            echo "- $label: **can go** at $latest. Drop when: $when ($check holds)." >> "$info"
            echo "$label can go at $latest. Drop when: $when" >> "$alerts"
            can_go=$((can_go + 1)) ;;
        no)
            echo "- $label: stays at $latest. Drop when: $when ($check does not hold)." >> "$info" ;;
        hand)
            echo "- $label: by hand. Drop when: $when" >> "$info"
            [ "$behind" -eq 0 ] || echo "Read $latest for $label. Drop when: $when" >> "$alerts" ;;
        *)
            echo "- $label: cannot tell at $latest, ${verdict#unknown }. Drop when: $when" >> "$info"
            echo "Read $latest for $label: its drop check cannot tell, ${verdict#unknown }. Drop when: $when" >> "$alerts" ;;
        esac
    done 5< "$work/my-rows"
    [ "$can_go" -eq 0 ] || notes="$notes${notes:+, }$(plural "$can_go" "patch change") can go"

    # A crate of a later series than its dependents take: whether a change can go there, so that a fix upstream is
    # known before the dependents reach it. Only that needs a person; a patch that does not apply there does not yet.
    if [ -n "$later" ]; then
        later_sum=$(jq -r --arg v "$later" '.versions[] | select(.num == $v) | .checksum' "$json")
        crate "$name" "$later" "$later_sum"
        later_tree=$work/crates/$name-$later
        while read -r patch <&4; do
            patch_state "$later_tree" "$here/patches/$patch" > "$work/state"
            states=$(while read -r state path; do printf '%s %s; ' "\`$path\`" "$(state_words "$state")"; done < "$work/state" | sed 's/; $//')
            echo "- \`$patch\` on $later: $states." >> "$info"
        done 4< "$work/mine"
        later_go=0
        while IFS="$tab" read -r patch part when check <&5; do
            label="\`$patch\`${part:+ ($part)}"
            verdict=$(holds "$later_tree" "$kind" "$check")
            case $verdict in
            yes)
                echo "- $label: **can go** at $later. Drop when: $when ($check holds)." >> "$info"
                echo "$label can go at $later, once the crates that depend on it take that series. Drop when: $when" >> "$alerts"
                later_go=$((later_go + 1)) ;;
            no) echo "- $label: stays at $later ($check does not hold)." >> "$info" ;;
            hand) ;;
            *) echo "- $label: cannot tell at $later, ${verdict#unknown }." >> "$info" ;;
            esac
        done 5< "$work/my-rows"
        [ "$later_go" -eq 0 ] || notes="$notes${notes:+, }$(plural "$later_go" "patch change") can go at $later"
    fi
    [ -z "$notes" ] || title="$title ($notes)"

    { echo; echo "### $name"; echo; cat "$info"; } >> "$work/sections"
    if [ -s "$alerts" ]; then
        first=$(head -n 1 "$alerts")
        echo "- **$name**: $first" >> "$work/needs"
        sed '1d; s/^/  - /' "$alerts" >> "$work/needs"
        echo "$title" >> "$work/title"
    fi
done 3< "$work/sources"

while read -r dir file; do
    grep -qxF "$file" "$work/claimed" || die "fetch.sh applies patches/$file to $dir, which is no pinned source's directory"
done < "$work/patches"

# --- The report ----------------------------------------------------------------------------------------------------

echo "The sources \`native/fetch.sh\` pins, against their upstream (\`native/upstream.sh\`, $(date -u +%Y-%m-%d))."
echo
echo "## Needs a person"
echo
if [ -s "$work/needs" ]; then
    cat "$work/needs"
    echo
    echo "To take a release: \`native/patches/README.md\`, \"Maintenance\". When a patch change can go, delete it from the patch and its row from the table."
else
    echo "Nothing: every source is at its newest release, and no patch change can go."
fi
echo
cat "$work/sections"

if [ -n "$out" ] && [ -s "$work/needs" ]; then
    echo "Native sources: $(sed 's/$/, /' "$work/title" | tr -d '\n' | sed 's/, $//')" > "$out/title"
    cp "$work/needs" "$out/findings"
fi
