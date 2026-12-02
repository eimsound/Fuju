# Reads a Fuju application's window back through UI Automation, Microsoft's own managed client (Windows
# PowerShell 5.1's UIAutomationClient), as an assistive technology does.
param(
    [long]$Handle,
    [string[]]$Invoke = @(),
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

function Wait-Condition([scriptblock]$condition, [int]$timeoutMs = 5000) {
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while (-not (& $condition)) {
        if ($watch.ElapsedMilliseconds -ge $timeoutMs) { return $false }
        Start-Sleep -Milliseconds 25
    }
    return $true
}

function Wait-Find($root, $name, [int]$timeoutMs = 5000) {
    $watch = [System.Diagnostics.Stopwatch]::StartNew()
    while ($true) {
        $found = Find $root $name
        if ($found -ne $null -or $watch.ElapsedMilliseconds -ge $timeoutMs) { return $found }
        Start-Sleep -Milliseconds 25
    }
}

$window = $A::FromHandle([IntPtr]$Handle)
if ($window -eq $null) { throw "no window" }
$walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
if (-not (Wait-Condition { $walker.GetFirstChild($window) -ne $null })) { throw "empty accessibility tree" }

Write-Output '== tree'
$beforeTree = (Dump $window 0 $Depth)
$beforeTree
$beforeSnapshot = ($beforeTree | Out-String)

foreach ($name in $Invoke) {
    $e = Wait-Find $window $name
    if ($e -eq $null) { Write-Output "no element named '$name'"; continue }
    $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Write-Output "invoked '$name'"
}
foreach ($name in $Expand) {
    $e = Wait-Find $window $name
    if ($e -eq $null) { Write-Output "no element named '$name'"; continue }
    $e.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
    Write-Output "expanded '$name'"
}
if ($Invoke.Count -gt 0 -or $Expand.Count -gt 0) {
    $null = Wait-Condition { ((Dump $window 0 $Depth) | Out-String) -ne $beforeSnapshot }
    Write-Output '== tree after'
    Dump $window 0 $Depth
}
