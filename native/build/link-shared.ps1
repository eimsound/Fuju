# Links fuju_native.lib into fuju_native.dll for JIT runs on Windows (Fuju.Native.targets, FujuNativeLinkShared).
#
#   powershell -File link-shared.ps1 <fuju_native.lib> <out.dll> <linker-args.txt>
#
# A Rust static library marks nothing for export, so the exports come from the archive's own symbol table:
# every public function of the C APIs it carries (prefixes below) goes into a module-definition file, which also
# makes the linker take the archive members that define them.
param([string]$Lib, [string]$Out, [string]$LinkerArgs)
$ErrorActionPreference = 'Stop'

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'The MSVC build tools are needed to link fuju_native.dll (Visual Studio C++ build tools).' }
$ver = (Get-Content (Join-Path $vs 'VC\Auxiliary\Build\Microsoft.VCToolsVersion.default.txt')).Trim()
$bin = Join-Path $vs "VC\Tools\MSVC\$ver\bin\Hostx64\x64"
$msvcLib = Join-Path $vs "VC\Tools\MSVC\$ver\lib\x64"
$kits = 'C:\Program Files (x86)\Windows Kits\10\Lib'
$sdk = (Get-ChildItem $kits | Where-Object Name -like '10.*' | Sort-Object Name | Select-Object -Last 1).FullName

$symbols = & (Join-Path $bin 'dumpbin.exe') /nologo /linkermember:2 $Lib
$names = $symbols | ForEach-Object { if ($_ -match '^\s+\d+\s+(\S+)$') { $Matches[1] } } |
    Where-Object { $_ -match '^(resvg_|fuju_|accesskit_|hr_|wgpu)' } | Sort-Object -Unique
$def = [System.IO.Path]::ChangeExtension($Out, '.def')
@('EXPORTS') + $names | Set-Content -Encoding ascii $def

$extra = @()
if (Test-Path $LinkerArgs) { $extra = Get-Content $LinkerArgs | Where-Object { $_ } }
# The archive is the only input, by design: the module-definition file picks its members (LNK4001 says there are no
# object files). The machine is stated, as the linker otherwise guesses it from the inputs (LNK4068).
& (Join-Path $bin 'link.exe') /nologo /DLL /MACHINE:X64 /IGNORE:4001 /OUT:$Out /DEF:$def $Lib @extra `
    "/LIBPATH:$msvcLib" "/LIBPATH:$sdk\um\x64" "/LIBPATH:$sdk\ucrt\x64"
exit $LASTEXITCODE
