# The delivery end to end on Windows, outside the repository: packs the packages an application on Windows uses (Fuju,
# Fuju.Fluent, Fuju.Windows, Fuju.Native.win-x64, Fuju.Sdk, Fuju.Templates, Fuju.Testing), creates an application
# from the template in a temporary directory that restores only from those packages (and nuget.org for the SDK's own
# packages), builds it, runs its tests under the JIT and as a Native AOT test executable, publishes it,
# packages it and checks the executable's manifest, icon and version resource, and, in the logged-on user's desktop
# session, launches the packaged executable and checks its first frame (first-frame.ps1; elsewhere the launch is skipped and said so).
#
#   powershell -NoProfile -File tools\delivery\e2e-windows.ps1 [-Keep]
#
# The packages carry a fixed revision (FujuSourceRevisionId of zeros) instead of the commit, so that their assemblies
# do not change from one commit to the next and an unchanged project is not built again; the commit in the packages
# and their source link are checked by the release workflow. The pack runs no analyzers: they report on the code,
# change nothing in the packages, and run in every other build of it. The Native AOT tests run in a copy of the
# application beside the other steps and are reported last.
#
# Runs on Windows with the .NET SDK of global.json, the MSVC build tools and the Windows SDK, and the native library
# built for win-x64 (native/build.sh). Nothing is installed into the user's profile: the template, the NuGet cache and
# the CLI's home are in the temporary directory, which is removed at the end unless -Keep is given.
param([switch]$Keep)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Set-Location $root
$Revision = '0000000000000000000000000000000000000000'
$Work = Join-Path ([System.IO.Path]::GetTempPath()) ("fuju-e2e-" + [System.IO.Path]::GetRandomFileName())
New-Item -ItemType Directory -Force $Work | Out-Null
$log = Join-Path $Work 'log.txt'
function Finish($code) {
    Set-Location $root
    Get-Job | Remove-Job -Force
    if ($Keep -or $code) { Write-Host "kept $Work" } else { Remove-Item -Recurse -Force $Work -ErrorAction SilentlyContinue }
    exit $code
}
function Step($name) { Write-Host -NoNewline ($name.PadRight(60)) }
function Ok($detail) { if ($detail) { Write-Host "ok  ($detail)" } else { Write-Host 'ok' } }
# Windows PowerShell turns each line a native command writes to a redirected stderr into an error, which 'Stop' would
# throw on: in the functions that run one, the preference is 'Continue' and the exit code alone says whether it failed.
function Run {
    $ErrorActionPreference = 'Continue'
    $command = $args[0]
    $rest = @($args | Select-Object -Skip 1)
    & $command @rest *>> $log
    if ($LASTEXITCODE) { Write-Host 'FAIL'; Get-Content $log -Tail 40; Write-Host 'E2E FAIL'; Finish 1 }
}
function Property($name) { $ErrorActionPreference = 'Continue'; dotnet msbuild Hello "-getProperty:$name" 2>> $log }
function Check($condition) { if (-not $condition) { Write-Host 'FAIL'; Get-Content $log -Tail 40; Write-Host 'E2E FAIL'; Finish 1 } }

$feed = Join-Path $root 'artifacts\package\release'
Step 'pack (the packages an application on Windows uses)'
Remove-Item -Recurse -Force $feed -ErrorAction SilentlyContinue
$filter = Join-Path $Work 'packages.slnf'
@"
{"solution": {"path": "$($root.Replace('\', '/'))/Fuju.Windows.slnx", "projects": ["src/Fuju/Fuju.csproj", "src/Fuju.Fluent/Fuju.Fluent.csproj",
  "src/Fuju.Windows/Fuju.Windows.csproj", "src/Fuju.Native/Fuju.Native.csproj", "src/Fuju.Sdk/Fuju.Sdk.csproj",
  "src/Fuju.Templates/Fuju.Templates.csproj", "src/Fuju.Testing/Fuju.Testing.csproj"]}}
"@ | Set-Content -Encoding ASCII $filter
Run dotnet pack $filter -c Release "-p:FujuSourceRevisionId=$Revision" -p:RunAnalyzersDuringBuild=false
$version = (Get-ChildItem $feed -Filter 'Fuju.Sdk.*.nupkg').Name -replace '^Fuju\.Sdk\.(.*)\.nupkg$', '$1'
foreach ($package in 'Fuju', 'Fuju.Fluent', 'Fuju.Windows', 'Fuju.Native.win-x64', 'Fuju.Sdk', 'Fuju.Templates', 'Fuju.Testing') {
    Check (Test-Path (Join-Path $feed "$package.$version.nupkg"))
}
Ok "$version, $((Get-ChildItem $feed -Filter *.nupkg).Count) packages"

Step 'every package: Apache-2.0, LICENSE, NOTICE, notices, readme'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$count = 0
foreach ($package in Get-ChildItem $feed -Filter *.nupkg) {
    $zip = [IO.Compression.ZipFile]::OpenRead($package.FullName)
    try {
        function Text($name) {
            $entry = $zip.GetEntry($name)
            if ($null -eq $entry) { return $null }
            $reader = New-Object IO.StreamReader($entry.Open())
            try { return $reader.ReadToEnd().Replace("`r`n", "`n") } finally { $reader.Dispose() }
        }
        foreach ($file in 'LICENSE', 'NOTICE', 'THIRD-PARTY-NOTICES') {
            Check ((Text $file) -ceq (Get-Content -Raw -Encoding UTF8 (Join-Path $root $file)).Replace("`r`n", "`n"))
        }
        $nuspec = Text ($zip.Entries | Where-Object { $_.FullName -like '*.nuspec' } | Select-Object -First 1).FullName
        Check ($nuspec.Contains('<license type="expression">Apache-2.0</license>') -and $nuspec.Contains('<readme>README.md</readme>'))
        $id = [regex]::Match($nuspec, '<id>(.*?)</id>').Groups[1].Value
        Check ((Text 'README.md').StartsWith("# $id`n"))
    } finally { $zip.Dispose() }
    $count++
}
Ok "$count packages"

$env:DOTNET_CLI_HOME = Join-Path $Work 'home'
$env:NUGET_PACKAGES = Join-Path $Work 'nuget'
$env:DOTNET_NOLOGO = '1'; $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
New-Item -ItemType Directory -Force $env:DOTNET_CLI_HOME, $env:NUGET_PACKAGES | Out-Null
@"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="fuju" value="$feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="fuju"><package pattern="Fuju" /><package pattern="Fuju.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content -Encoding UTF8 (Join-Path $Work 'nuget.config')

Step 'dotnet new install Fuju.Templates (into the temporary home)'
Run dotnet new install (Join-Path $feed "Fuju.Templates.$version.nupkg")
Check (Test-Path (Join-Path $env:DOTNET_CLI_HOME '.templateengine'))
Ok

Step 'dotnet new fuju -n Hello'
Set-Location $Work
Run dotnet new fuju -n Hello
Set-Location (Join-Path $Work 'Hello')
Check ((Get-Content global.json -Raw) -match [regex]::Escape("`"Fuju.Sdk`": `"$version`""))
# The name replaces the template's MyApp, and the property the build reads keeps its own name.
Check ((Get-Content (Join-Path 'Hello' 'Hello.csproj') -Raw).Contains('<FujuAppName>Hello</FujuAppName>'))
Ok

# The Native AOT tests, in a copy of the application, beside the steps below; the job ends with "exit <code>".
$aotDir = Join-Path $Work 'aot'
New-Item -ItemType Directory $aotDir | Out-Null
Copy-Item -Recurse (Join-Path $Work 'Hello') $aotDir
$aot = Start-Job -ArgumentList (Join-Path $aotDir 'Hello') -ScriptBlock {
    param($dir)
    Set-Location $dir
    $t = [Diagnostics.Stopwatch]::StartNew()
    dotnet publish Hello.Tests -c Release 2>&1 | Out-String
    if (-not $LASTEXITCODE) { .\Hello.Tests\bin\Release\net11.0\win-x64\publish\Hello.Tests.exe 2>&1 | Out-String }
    "$([int]$t.Elapsed.TotalSeconds) s"
    "exit $LASTEXITCODE"
}

Step 'the application carries no licence of Fuju''s'
Check ($null -eq (Get-ChildItem -Recurse -File | Where-Object { $_.Name -match '^(LICENSE|NOTICE|THIRD-PARTY)' }))
Check ($null -eq (Get-ChildItem -Recurse -File -Exclude *.png | Select-String -SimpleMatch 'Apache'))
Check ([string]::IsNullOrEmpty((Property PackageLicenseExpression)))
Check ([string]::IsNullOrEmpty((Property Copyright)))
Ok

Step 'dotnet build'
$t = [Diagnostics.Stopwatch]::StartNew()
Run dotnet build Hello.slnx
Ok "$([int]$t.Elapsed.TotalSeconds) s"

Step 'the generated Main runs in a single-threaded apartment (OLE: drag and drop, the shell dialogs)'
# A full compile: after the build above an incremental one skips the compiler and so emits no generated files.
Run dotnet build Hello --no-incremental -p:EmitCompilerGeneratedFiles=true
$sta = Get-ChildItem -Recurse -Filter *.cs (Join-Path 'Hello' 'obj') | Select-String -SimpleMatch '[global::System.STAThread]'
Check ($null -ne $sta)
Ok

Step 'dotnet test (JIT)'
Run dotnet test
Ok

Step 'dotnet publish Hello -c Release (Native AOT)'
Run dotnet publish Hello -c Release
$exe = 'Hello\bin\Release\net11.0\win-x64\publish\Hello.exe'
Check (Test-Path $exe)
# The x64 baseline of release builds (Fuju.ReleaseOptimisation.props from the package): AVX2, and the message for
# processors without it linked into the windowed executable.
$native = 'Hello\obj\Release\net11.0\win-x64\native'
Check ((Get-Content "$native\Hello.ilc.rsp") -contains '--instruction-set:x86-64-v3')
Check ((Get-Content "$native\link.rsp" -Raw) -match 'fuju-instruction-set-x86-64-v3\.obj')
Ok "$((Get-Item $exe).Length) bytes, x86-64-v3"

Step 'dotnet publish Hello -c Release -p:FujuPackage=true'
Run dotnet publish Hello -c Release -p:FujuPackage=true
$packaged = (Resolve-Path 'Hello\bin\Release\net11.0\win-x64\package\Hello.exe').Path
$zip = 'Hello\bin\Release\net11.0\win-x64\package\Hello-1.0.0-win-x64.zip'
Check ((Test-Path $packaged) -and (Test-Path $zip))
$info = (Get-Item $packaged).VersionInfo
Check ($info.FileVersion -eq '1.0.0.0' -and $info.ProductName -eq 'Hello')
$mt = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin\*\x64\mt.exe' | Select-Object -Last 1
$manifest = Join-Path $Work 'manifest.xml'
Run $mt.FullName -nologo "-inputresource:$packaged;#1" "-out:$manifest"
$m = Get-Content $manifest -Raw
Check ($m -match 'PerMonitorV2' -and $m -match 'longPathAware' -and $m -match '8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a')
Add-Type -Namespace FujuE2E -Name Shell -MemberDefinition '[DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern uint ExtractIconExW(string file, int index, System.IntPtr[] large, System.IntPtr[] small, uint count);'
$icons = [FujuE2E.Shell]::ExtractIconExW($packaged, -1, $null, $null, 0)
Check ($icons -ge 1)
Ok "$((Get-Item $packaged).Length) bytes, manifest, $icons icon, version $($info.FileVersion)"

Step 'launch the packaged executable and check its first frame'
$session = (Get-Process -Id $PID).SessionId
if ($session -eq 0) {
    Write-Host 'skipped (no desktop session: session 0)'
} else {
    & (Join-Path $PSScriptRoot 'first-frame.ps1') -Exe $packaged *>> $log
    if ($LASTEXITCODE) { Write-Host 'FAIL'; Get-Content $log -Tail 40; Write-Host 'E2E FAIL'; Finish 1 }
    Ok
}

Step 'tests as a Native AOT executable'
$out = @(Receive-Job $aot -Wait)
$out *>> $log
Check ($out.Count -ge 2 -and $out[-1] -eq 'exit 0')
Ok $out[-2]

Write-Host 'E2E PASS'
Finish 0
