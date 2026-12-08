param(
    [switch]$Rebuild,
    [string]$RuntimeVersion = '10.0.11'
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if ($Rebuild) { & .\build.ps1 -UiTests -Publish; if ($LASTEXITCODE -ne 0) { throw 'Release validation failed.' } }
    $artifacts = Join-Path $PSScriptRoot 'artifacts'
    $app = Join-Path $artifacts 'CriticalNodes-win-x64'
    if (-not (Test-Path (Join-Path $app 'CriticalNodes.WinForms.exe'))) { throw 'Run build.ps1 -Publish first.' }
    foreach ($name in @('README.md', 'LICENSE', 'NOTICE.md')) { Copy-Item (Join-Path $PSScriptRoot $name) $app -Force }
    $licenses = Join-Path $app 'licenses'
    New-Item -ItemType Directory -Force $licenses | Out-Null
    $core = Join-Path $env:USERPROFILE ".nuget\packages\microsoft.netcore.app.runtime.win-x64\$RuntimeVersion"
    $desktop = Join-Path $env:USERPROFILE ".nuget\packages\microsoft.windowsdesktop.app.runtime.win-x64\$RuntimeVersion"
    Copy-Item (Join-Path $core 'LICENSE.TXT') (Join-Path $licenses 'DOTNET-LICENSE.txt') -Force
    Copy-Item (Join-Path $core 'THIRD-PARTY-NOTICES.TXT') (Join-Path $licenses 'DOTNET-THIRD-PARTY-NOTICES.txt') -Force
    Copy-Item (Join-Path $desktop 'LICENSE') (Join-Path $licenses 'WINFORMS-LICENSE.txt') -Force

    $source = Join-Path $artifacts 'source-package'
    if (Test-Path $source) { Remove-Item $source -Recurse -Force }
    New-Item -ItemType Directory -Force $source | Out-Null
    foreach ($name in @('CriticalNodes.sln', 'Directory.Build.props', 'global.json', '.gitignore', 'README.md', 'LICENSE', 'NOTICE.md', 'build.ps1', 'package.ps1', 'Run Critical Nodes.cmd')) {
        Copy-Item (Join-Path $PSScriptRoot $name) $source
    }
    foreach ($folder in @('src', 'tests', 'docs')) {
        $base = Join-Path $PSScriptRoot $folder
        Get-ChildItem $base -Recurse -File | Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } | ForEach-Object {
            $relative = $_.FullName.Substring($PSScriptRoot.Length + 1)
            $destination = Join-Path $source $relative
            New-Item -ItemType Directory -Force (Split-Path $destination -Parent) | Out-Null
            Copy-Item $_.FullName $destination
        }
    }
    $proof = Join-Path $source 'docs\validation'
    New-Item -ItemType Directory -Force $proof | Out-Null
    if (Test-Path (Join-Path $artifacts 'final-validation.txt')) { Copy-Item (Join-Path $artifacts 'final-validation.txt') $proof }
    if (Test-Path (Join-Path $artifacts 'ui-tests')) {
        Get-ChildItem (Join-Path $artifacts 'ui-tests') -File -Include '*.png', '*.txt' | Copy-Item -Destination $proof
        # -Include behavior varies by PowerShell version; select names explicitly.
        Get-ChildItem (Join-Path $artifacts 'ui-tests') -File | Where-Object { $_.Extension -in @('.png', '.txt') -and $_.Name -ne 'roundtrip.txt' } | Copy-Item -Destination $proof -Force
    }
    $appZip = Join-Path $artifacts 'CriticalNodes-Windows-x64.zip'
    $sourceZip = Join-Path $artifacts 'CriticalNodes-CSharp-Source.zip'
    Compress-Archive -Path (Join-Path $app '*') -DestinationPath $appZip -CompressionLevel Optimal -Force
    # Compress-Archive omits dotfiles, so add .gitignore explicitly afterward.
    Compress-Archive -Path (Join-Path $source '*') -DestinationPath $sourceZip -CompressionLevel Optimal -Force
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::Open($sourceZip, [System.IO.Compression.ZipArchiveMode]::Update)
    try { if (-not $zip.GetEntry('.gitignore')) { [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $source '.gitignore'), '.gitignore') | Out-Null } }
    finally { $zip.Dispose() }
    Get-Item $appZip, $sourceZip | Select-Object FullName, Length
}
finally { Pop-Location }
