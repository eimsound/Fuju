// Prints the size of the first on-screen window owned by a process name ("480x320 at 120,300"), or nothing.
// Reads only the window list's owner and bounds, which need no screen recording permission.
//   swiftc -o window-of tools/delivery/window-of.swift && ./window-of <process name>
import CoreGraphics
import Foundation

let owner = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : ""
let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
for window in windows where (window[kCGWindowOwnerName as String] as? String) == owner {
    guard let bounds = window[kCGWindowBounds as String] as? [String: Double],
          (window[kCGWindowLayer as String] as? Int) == 0 else { continue }
    print("window \(Int(bounds["Width"] ?? 0))x\(Int(bounds["Height"] ?? 0))")
    exit(0)
}
