# Run only on a disposable, hosted Windows machine without a pre-existing installation.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $IsWindows) {
    throw 'A fresh GitHub-hosted Windows runner is required.'
}
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
Set-Location -LiteralPath $root
$local = [Environment]::GetFolderPath('LocalApplicationData')
$install = Join-Path $local 'Programs\Moltrax Music'
$settings = Join-Path $local 'MoltraxMusicDesktop'
$registry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MoltraxMusicDesktop'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Moltrax Music.lnk'
$setup = Join-Path $root 'dist\Moltrax-Music-Setup-x64.exe'
$app = Join-Path $install 'MoltraxMusic.exe'
$uninstall = Join-Path $install 'Uninstall.exe'
foreach ($path in @($install,$settings,$shortcut,$registry)) {
    if (Test-Path -LiteralPath $path) { throw 'Not a fresh Windows account.' }
}
function Invoke-MusicInstaller([string]$Binary,[int]$Expected=0) {
    $proc = Start-Process -FilePath $Binary -ArgumentList '/S' -WindowStyle Hidden -Wait -PassThru
    if ($proc.ExitCode -ne $Expected) { throw "Unexpected installer exit $($proc.ExitCode). Expected $Expected." }
}
function Assert-FirstLaunch([string]$Binary,[bool]$TestLock) {
    $proc = Start-Process -FilePath $Binary -WindowStyle Normal -PassThru
    try {
        for ($i = 0; $i -lt 100; $i++) {
            $proc.Refresh()
            if ($proc.HasExited -or $proc.MainWindowTitle -eq 'Moltrax Music') { break }
            Start-Sleep -Milliseconds 200
        }
        if ($proc.HasExited -or $proc.MainWindowTitle -ne 'Moltrax Music') { throw 'First run setup window missing.' }
        if ($TestLock) { Invoke-MusicInstaller $setup 2 }
        if (-not $proc.CloseMainWindow() -or -not $proc.WaitForExit(8000)) { throw 'Could not close first run UI.' }
        if (Test-Path -LiteralPath $settings) { throw 'Unexpected saved connection before consent.' }
    } finally {
        if (-not $proc.HasExited) { $proc.Kill() }
        $proc.Dispose()
    }
}
$portable = Join-Path $root 'out\portable-check'
Expand-Archive -LiteralPath 'dist\Moltrax-Music-Portable-x64.zip' -DestinationPath $portable
if (@(Get-ChildItem -LiteralPath $portable -File).Count -ne 4) { throw 'Unexpected portable files.' }
$hash = (Get-FileHash -LiteralPath 'out\windows\MoltraxMusic.exe').Hash
if ((Get-FileHash -LiteralPath (Join-Path $portable 'MoltraxMusic.exe')).Hash -ne $hash) { throw 'Portable hash mismatch.' }
Assert-FirstLaunch (Join-Path $portable 'MoltraxMusic.exe') $false
Invoke-MusicInstaller $setup
if ((Get-FileHash -LiteralPath $app).Hash -ne $hash -or -not (Test-Path -LiteralPath $shortcut) -or
    (Get-ItemProperty -LiteralPath $registry).DisplayVersion -ne '1.0.0') { throw 'Install verification failed.' }
Assert-FirstLaunch $app $true
$sentinel = Join-Path $install 'unrelated.txt'
'leave in place' | Set-Content -LiteralPath $sentinel
New-Item -ItemType Directory -Path $settings | Out-Null
$pending = Join-Path $settings 'setup.bin'
'synthetic' | Set-Content -LiteralPath $pending
Invoke-MusicInstaller $setup
if (-not (Test-Path -LiteralPath $pending) -or (Get-FileHash -LiteralPath $app).Hash -ne $hash) { throw 'Upgrade changed local state.' }
Invoke-MusicInstaller $uninstall
foreach ($path in @($app,$pending,$registry,$shortcut,$uninstall)) {
    if (Test-Path -LiteralPath $path) { throw 'Uninstall left an application file.' }
}
if (-not (Test-Path -LiteralPath $sentinel)) { throw 'Uninstall removed an unrelated file.' }
Write-Output 'Installed and portable first run, explicit opt-in, upgrade lock, settings retention and scoped uninstall passed.'
