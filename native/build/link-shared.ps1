# Links a static archive into a DLL for JIT runs on Windows (FujuNativeLinkShared).
#
#   powershell -File link-shared.ps1 <module.lib> <out.dll> <linker-args.txt> <prefixes>
#
# A Rust static library marks nothing for export, so the exports come from the archive's own symbol table:
# every public function of the C APIs it carries (semicolon-separated prefixes) goes into a module-definition file, which also
# makes the linker take the archive members that define them.
param([string]$Lib, [string]$Out, [string]$LinkerArgs, [string]$Prefixes)
$ErrorActionPreference = 'Stop'

$patterns = $Prefixes -split ';' | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
    ForEach-Object { [regex]::Escape($_) }
if (-not $patterns) { throw "WindowsExportPrefixes for $Lib needs at least one non-empty prefix." }
$pattern = '^(' + ($patterns -join '|') + ')'

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw "The MSVC build tools are needed to link $Out (Visual Studio C++ build tools)." }
$ver = (Get-Content (Join-Path $vs 'VC\Auxiliary\Build\Microsoft.VCToolsVersion.default.txt')).Trim()
$bin = Join-Path $vs "VC\Tools\MSVC\$ver\bin\Hostx64\x64"
$msvcLib = Join-Path $vs "VC\Tools\MSVC\$ver\lib\x64"
$kits = 'C:\Program Files (x86)\Windows Kits\10\Lib'
$sdk = (Get-ChildItem $kits | Where-Object Name -like '10.*' | Sort-Object Name | Select-Object -Last 1).FullName

$symbols = & (Join-Path $bin 'dumpbin.exe') /nologo /linkermember:2 $Lib
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$names = $symbols | ForEach-Object { if ($_ -match '^\s+\d+\s+(\S+)$') { $Matches[1] } } |
    Where-Object { $_ -cmatch $pattern } | Sort-Object -Unique
if (-not $names) { throw "No exports in $Lib match WindowsExportPrefixes '$Prefixes'." }
$def = [System.IO.Path]::ChangeExtension($Out, '.def')
@('EXPORTS') + $names | Set-Content -Encoding ascii $def

$extra = @()
if (Test-Path $LinkerArgs) { $extra = Get-Content $LinkerArgs | Where-Object { $_ } }
# The archive is the only input, by design: the module-definition file picks its members (LNK4001 says there are no
# object files). The machine is stated, as the linker otherwise guesses it from the inputs (LNK4068).
& (Join-Path $bin 'link.exe') /nologo /DLL /MACHINE:X64 /IGNORE:4001 /OUT:$Out /DEF:$def $Lib @extra `
    "/LIBPATH:$msvcLib" "/LIBPATH:$sdk\um\x64" "/LIBPATH:$sdk\ucrt\x64"
exit $LASTEXITCODE
