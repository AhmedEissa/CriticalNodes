param(
    [switch]$Publish,
    [switch]$SkipTests,
    [switch]$UiTests
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
$previous = @{}
$names = @('MSBuildEnableWorkloadResolver', 'ProgramFiles', 'ProgramFiles(x86)', 'ProgramW6432')
foreach ($name in $names) { $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
try {
    # These overrides apply to this process only; no machine settings change.
    $env:MSBuildEnableWorkloadResolver = 'false'
    if (-not $env:ProgramFiles) { $env:ProgramFiles = Join-Path $env:SystemDrive 'Program Files' }
    if (-not ${env:ProgramFiles(x86)}) { ${env:ProgramFiles(x86)} = Join-Path $env:SystemDrive 'Program Files (x86)' }
    if (-not $env:ProgramW6432) { $env:ProgramW6432 = $env:ProgramFiles }
    dotnet build CriticalNodes.sln -c Release --disable-build-servers -m:1
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    if (-not $SkipTests) {
        dotnet run --project tests\CriticalNodes.Tests -c Release --no-build -- (Join-Path $PSScriptRoot 'src\CriticalNodes.WinForms\Networks')
        if ($LASTEXITCODE -ne 0) { throw 'Core/file regression tests failed.' }
    }
    if ($UiTests) {
        $exe = Join-Path $PSScriptRoot 'src\CriticalNodes.WinForms\bin\Release\net10.0-windows\CriticalNodes.WinForms.exe'
        $shots = Join-Path $PSScriptRoot 'artifacts\ui-tests'
        $process = Start-Process -FilePath $exe -ArgumentList @('--shots', ('"' + $shots + '"')) -PassThru -Wait
        if ($process.ExitCode -ne 0) { throw "WinForms smoke tests failed. See $shots\ui-tests.txt." }
    }
    if ($Publish) {
        dotnet publish src\CriticalNodes.WinForms\CriticalNodes.WinForms.csproj -c Release -r win-x64 --self-contained true --disable-build-servers -m:1 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o artifacts\CriticalNodes-win-x64
        if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    }
}
finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
    Pop-Location
}
