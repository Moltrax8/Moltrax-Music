[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Set-Location -LiteralPath $root
if (-not $IsWindows -or $PSVersionTable.PSVersion.Major -lt 7) { throw 'Use PowerShell 7 on Windows x64.' }
$nsis = Get-Command 'makensis.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1
if (-not $nsis) { $nsis = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'NSIS\makensis.exe' }
if (-not (Test-Path -LiteralPath $nsis -PathType Leaf)) { throw 'Install NSIS 3.x first.' }
$stage = Join-Path $root 'out\windows'
$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Path $stage,$dist -Force | Out-Null
& dotnet publish 'windows\MoltraxMusic.csproj' -c Release -r win-x64 --self-contained true -o $stage --disable-build-servers -p:UseSharedCompilation=false -warnaserror
if ($LASTEXITCODE) { throw 'Windows publish failed.' }

$assets = Get-Content -LiteralPath 'windows\obj\project.assets.json' -Raw | ConvertFrom-Json -AsHashtable
$packs = @($assets.packageFolders.Keys)
$notices = foreach ($runtime in @('Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64')) {
    $sources = foreach ($folder in $packs) {
        $base = Join-Path $folder $runtime.ToLowerInvariant()
        if (Test-Path -LiteralPath $base) {
            Get-ChildItem -LiteralPath $base -Directory | Where-Object { $_.Name -match '^10[.]0[.]\d+$' }
        }
    }
    $pack = $sources | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    if (-not $pack) { throw "Missing license directory for $runtime. Restore the Windows runtime pack." }
    $docs = Get-ChildItem -LiteralPath $pack.FullName -File | Where-Object { $_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)([.]txt)?$' }
    if (-not $docs) { throw "License missing for $runtime" }
    foreach ($f in $docs) {
        "$runtime $($pack.Name) / $($f.Name)"
        Get-Content -LiteralPath $f.FullName -Raw
    }
}
$notices | Set-Content -LiteralPath (Join-Path $stage 'NOTICE.txt') -Encoding utf8
Copy-Item -LiteralPath 'docs\Quick-start.txt' -Destination (Join-Path $stage 'Quick start.txt') -Force
Copy-Item -LiteralPath 'LICENSE' -Destination $stage -Force
& $nsis '/V2' '/WX' 'installer\Music.nsi'
if ($LASTEXITCODE) { throw 'NSIS failed.' }
$setup = Join-Path $dist 'Moltrax-Music-Setup-x64.exe'
$portable = Join-Path $dist 'Moltrax-Music-Portable-x64.zip'
$widget = Join-Path $dist 'Moltrax-Music-Widget.zip'
$files = @('MoltraxMusic.exe','NOTICE.txt','Quick start.txt','LICENSE') | ForEach-Object { Join-Path $stage $_ }
Compress-Archive -LiteralPath $files -DestinationPath $portable -Force
Compress-Archive -LiteralPath @('widget\moltrax-music.js','widget\moltrax-music.css','docs\Widget.md','LICENSE') -DestinationPath $widget -Force
$lines = foreach ($path in @($setup,$portable,$widget)) {
    $sha = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    $sha + '  ' + (Split-Path -Leaf $path)
}
$lines | Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
$lines
