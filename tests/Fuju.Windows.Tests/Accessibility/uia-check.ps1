# Reads a Fuju application's window back through UI Automation, Microsoft's own managed client (Windows
# PowerShell 5.1's UIAutomationClient), as an assistive technology does: starts the executable, waits for its
# window, prints the control view of the UI Automation tree (control type, name, value, toggle and range state,
# bounding rectangle), optionally invokes elements by name, prints the tree again and closes the program.
# UIAutomationTests runs it with -Handle, which reads an existing window (a test's hidden window) and closes nothing;
# with -Exe it starts a program, in the interactive desktop session, where its window can be shown:
#
#   powershell -NoProfile -File uia-check.ps1 -Exe Counter.exe -Invoke "+","+"
param(
    [string]$Exe,
    [long]$Handle = 0,
    [string[]]$Invoke = @(),
    [string[]]$Toggle = @(),
    [string[]]$Expand = @(),
    [int]$Depth = 12
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]

function Describe($e) {
    $c = $e.Current
    $text = "$($c.ControlType.ProgrammaticName -replace 'ControlType\.','') '$($c.Name)'"
    if ($c.LocalizedControlType) { $text += " ($($c.LocalizedControlType))" }
    $r = $c.BoundingRectangle
    if (-not $r.IsEmpty) { $text += " [$([int]$r.X),$([int]$r.Y) $([int]$r.Width)x$([int]$r.Height)]" }
    if ($c.HasKeyboardFocus) { $text += ' focused' }
    if (-not $c.IsEnabled) { $text += ' disabled' }
    $p = $null
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$p)) { $text += " value='$($p.Current.Value)'" }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern, [ref]$p)) { $text += " toggle=$($p.Current.ToggleState)" }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.RangeValuePattern]::Pattern, [ref]$p)) { $text += " range=$($p.Current.Value) in [$($p.Current.Minimum), $($p.Current.Maximum)]" }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$p)) { $text += " selected=$($p.Current.IsSelected)" }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$p)) { $text += " expand=$($p.Current.ExpandCollapseState)" }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$p)) { $text += ' invoke' }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.TextPattern]::Pattern, [ref]$p)) { $text += ' text' }
    if ($e.TryGetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern, [ref]$p)) { $text += " scroll=$([int]$p.Current.VerticalScrollPercent)%" }
    return $text
}

function Dump($e, $indent, $left) {
    Write-Output ("  " * $indent + (Describe $e))
    if ($left -le 0) { return }
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $child = $walker.GetFirstChild($e)
    while ($child -ne $null) {
        Dump $child ($indent + 1) ($left - 1)
        $child = $walker.GetNextSibling($child)
    }
}

function Find($root, $name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, $name)
    return $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

$process = $null
if ($Handle -ne 0) { $window = $A::FromHandle([IntPtr]$Handle) } else { $process = Start-Process -FilePath $Exe -PassThru; $window = $null }
try {
    for ($i = 0; $i -lt 100 -and $window -eq $null; $i++) {
        Start-Sleep -Milliseconds 100
        $process.Refresh()
        if ($process.MainWindowHandle -ne [IntPtr]::Zero) { $window = $A::FromHandle($process.MainWindowHandle) }
    }
    if ($window -eq $null) { throw "no window" }
    Start-Sleep -Milliseconds 300
    Write-Output '== tree'
    Dump $window 0 $Depth
    foreach ($name in $Invoke) {
        $e = Find $window $name
        if ($e -eq $null) { Write-Output "no element named '$name'"; continue }
        $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
        Write-Output "invoked '$name'"
        Start-Sleep -Milliseconds 150
    }
    foreach ($name in $Toggle) {
        $e = Find $window $name
        if ($e -eq $null) { Write-Output "no element named '$name'"; continue }
        $e.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
        Write-Output "toggled '$name'"
        Start-Sleep -Milliseconds 150
    }
    foreach ($name in $Expand) {
        $e = Find $window $name
        if ($e -eq $null) { Write-Output "no element named '$name'"; continue }
        $e.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
        Write-Output "expanded '$name'"
        Start-Sleep -Milliseconds 150
    }
    if ($Invoke.Count -gt 0 -or $Toggle.Count -gt 0 -or $Expand.Count -gt 0) {
        Start-Sleep -Milliseconds 300
        Write-Output '== tree after'
        Dump $window 0 $Depth
    }
}
finally {
    if ($process -eq $null) { }
    elseif (-not $process.HasExited) { $process.CloseMainWindow() | Out-Null; Start-Sleep -Milliseconds 500 }
    if ($process -ne $null -and -not $process.HasExited) { $process.Kill() }
}
