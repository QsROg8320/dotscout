$ErrorActionPreference = 'Stop'

$installDir = 'C:\tools\dotscout'
$exe        = Join-Path $installDir 'DotScout.Cli.exe'
$cmd        = Join-Path $installDir 'dotscout.cmd'
$repoRoot   = $PSScriptRoot

Write-Host "==> Publishing DotScout.Cli to $installDir ..."
New-Item -ItemType Directory -Force $installDir | Out-Null
dotnet publish "$repoRoot\src\DotScout.Cli" -c Release -r win-x64 --self-contained -o $installDir

if (-not (Test-Path $exe)) {
    Write-Error "Publish failed: $exe not found."
    exit 1
}

Write-Host "==> Creating dotscout.cmd wrapper (PowerShell / CMD) ..."
Set-Content $cmd "@echo off`r`n`"%~dp0DotScout.Cli.exe`" %*" -NoNewline

Write-Host "==> Copying dotscout.exe (Git Bash / any exe-only shell) ..."
Copy-Item $exe (Join-Path $installDir 'dotscout.exe') -Force

Write-Host "==> Adding $installDir to User PATH ..."
$current = [Environment]::GetEnvironmentVariable('PATH', 'User')
if ($current -notlike "*$installDir*") {
    [Environment]::SetEnvironmentVariable('PATH', "$current;$installDir", 'User')
    Write-Host "    Added."
} else {
    Write-Host "    Already present, skipped."
}

Write-Host "==> Refreshing PATH in current session ..."
$env:PATH = [Environment]::GetEnvironmentVariable('PATH', 'Machine') + ';' +
            [Environment]::GetEnvironmentVariable('PATH', 'User')

Write-Host ""
Write-Host "==> Verifying ..."
& $exe --version

Write-Host ""
Write-Host "Done. 'dotscout' is now available in all terminals, Git Bash, and Claude Code."
