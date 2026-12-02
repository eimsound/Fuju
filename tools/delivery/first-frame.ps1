# Launches a packaged Fuju application in the desktop session without activating it (STARTUPINFO asks for
# SW_SHOWNOACTIVATE, which the first ShowWindow of the process uses instead of its own SW_SHOWNORMAL), captures its window's first frame with
# PrintWindow (PW_RENDERFULLCONTENT, which reads what DirectComposition shows) and checks that the client area was
# drawn: that it is not one flat colour (a window nothing was presented to reads as one colour, black for a surface
# without a redirection bitmap), but has at least 50 sampled pixels in strong contrast (96 or more in a channel) with
# its most common colour, which any drawn text, edge or image gives. How much of the window is one background colour
# is printed but not required: a window full of content (the gallery's) has less than half of it. Ends the
# application after about three seconds. Used by tools/delivery/e2e-windows.ps1.
param([Parameter(Mandatory = $true)][string]$Exe)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class FujuFrame {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hwnd, ref POINT point);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct STARTUPINFO {
        public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }
    [StructLayout(LayoutKind.Sequential)] public struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern bool CreateProcessW(string app, string command, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr handle);
    public static int StartInactive(string exe) {
        var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
        si.dwFlags = 1; si.wShowWindow = 4; // STARTF_USESHOWWINDOW, SW_SHOWNOACTIVATE
        PROCESS_INFORMATION pi;
        if (!CreateProcessW(exe, null, IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, System.IO.Path.GetDirectoryName(exe), ref si, out pi))
            throw new System.ComponentModel.Win32Exception();
        CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
        return pi.dwProcessId;
    }
}
'@
$process = Get-Process -Id ([FujuFrame]::StartInactive($Exe))
try {
    $hwnd = [IntPtr]::Zero
    for ($i = 0; $i -lt 50 -and $hwnd -eq [IntPtr]::Zero; $i++) {
        Start-Sleep -Milliseconds 100
        $process.Refresh()
        $hwnd = $process.MainWindowHandle
    }
    if ($hwnd -eq [IntPtr]::Zero) { 'no window appeared'; exit 1 }
    Start-Sleep -Milliseconds 1500
    $window = New-Object FujuFrame+RECT
    [void][FujuFrame]::GetWindowRect($hwnd, [ref]$window)
    $client = New-Object FujuFrame+RECT
    [void][FujuFrame]::GetClientRect($hwnd, [ref]$client)
    $origin = New-Object FujuFrame+POINT
    [void][FujuFrame]::ClientToScreen($hwnd, [ref]$origin)
    $width = $window.Right - $window.Left; $height = $window.Bottom - $window.Top
    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $hdc = $graphics.GetHdc()
    $printed = [FujuFrame]::PrintWindow($hwnd, $hdc, 2)
    $graphics.ReleaseHdc($hdc); $graphics.Dispose()
    if (-not $printed) { 'PrintWindow failed'; exit 1 }
    $offsetX = $origin.X - $window.Left; $offsetY = $origin.Y - $window.Top
    $counts = @{}; $samples = 0; $minLuma = 255; $maxLuma = 0
    $pixels = New-Object 'System.Collections.Generic.List[int]'
    for ($y = $offsetY; $y -lt $offsetY + $client.Bottom; $y += 2) {
        for ($x = $offsetX; $x -lt $offsetX + $client.Right; $x += 2) {
            $c = $bitmap.GetPixel($x, $y)
            $key = $c.ToArgb(); $counts[$key] = 1 + [int]$counts[$key]; $samples++
            $pixels.Add($key)
            $luma = [int](0.2126 * $c.R + 0.7152 * $c.G + 0.0722 * $c.B)
            if ($luma -lt $minLuma) { $minLuma = $luma }; if ($luma -gt $maxLuma) { $maxLuma = $luma }
        }
    }
    $bitmap.Dispose()
    $top = ($counts.GetEnumerator() | Sort-Object Value -Descending | Select-Object -First 1)
    $background = [System.Drawing.Color]::FromArgb($top.Key)
    $share = [math]::Round(100 * $top.Value / $samples)
    $contrast = 0
    foreach ($key in $pixels) {
        $p = [System.Drawing.Color]::FromArgb($key)
        if ([math]::Max([math]::Abs($p.R - $background.R), [math]::Max([math]::Abs($p.G - $background.G), [math]::Abs($p.B - $background.B))) -ge 96) { $contrast++ }
    }
    "client $($client.Right) x $($client.Bottom); most common colour ($($background.R), $($background.G), $($background.B)) over $share %; luma $minLuma..$maxLuma; $contrast contrasting pixels"
    if ($contrast -lt 50) { 'FIRST FRAME FAIL'; exit 1 }
    'FIRST FRAME PASS'
    exit 0
}
finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force }
}
