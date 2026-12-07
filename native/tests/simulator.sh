#!/bin/sh
# Creates and boots an iPhone simulator of the newest iOS runtime of at least <minimum iOS>, and prints its UDID; the
# caller shuts it down and deletes it. A machine that has just started (a build machine) lists a runtime only once it
# is mounted, and which device types a runtime runs changes with the Xcode, so this waits for one and takes its device.
#
#   udid=$(sh native/tests/simulator.sh <minimum iOS major version> <name>)
#
# Used by native/tests/run.sh and tools/delivery/e2e-ios.sh.
set -eu
min=${1:?usage: simulator.sh <minimum iOS> <name>}
name=${2:?usage: simulator.sh <minimum iOS> <name>}
pick='import json, sys
r = [x for x in json.load(sys.stdin)["runtimes"] if x["platform"] == "iOS" and x["isAvailable"]]
r = [x for x in r if int(x["version"].split(".")[0]) >= int(sys.argv[1])]
r = [x for x in r if any(d["productFamily"] == "iPhone" for d in x["supportedDeviceTypes"])]
if r:
    x = max(r, key=lambda x: [int(p) for p in x["version"].split(".")])
    print(x["identifier"], next(d["identifier"] for d in x["supportedDeviceTypes"] if d["productFamily"] == "iPhone"))'
tries=0
until sim=$(xcrun simctl list runtimes -j | python3 -I -c "$pick" "$min") && [ -n "$sim" ]; do
    tries=$((tries + 1))
    [ "$tries" -lt 36 ] || { xcrun simctl list runtimes >&2; echo "simulator.sh: no simulator runtime of iOS $min or later" >&2; exit 1; }
    sleep 5
done
udid=$(xcrun simctl create "$name" "${sim#* }" "${sim% *}")
xcrun simctl bootstatus "$udid" -b >/dev/null || { xcrun simctl delete "$udid" >/dev/null 2>&1 || true; exit 1; }
echo "simulator: $sim ($udid)" >&2
echo "$udid"
