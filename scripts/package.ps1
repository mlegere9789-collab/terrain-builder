<#
.SYNOPSIS
  Builds the Terrain Builder package on Windows: checks what the build needs, then runs scripts/package.sh with Git for Windows' bash.

.DESCRIPTION
  Open PowerShell in the folder of the source code and run:    .\scripts\package.ps1                                   (a developer build, unsigned)
                                                                .\scripts\package.ps1 -CheckSigning                      (only the signing dry run, seconds)
                                                                .\scripts\package.ps1 -Release -ManifestUrl https://example-host.test/page -RequireSigned
  (if PowerShell refuses to run the script: powershell -ExecutionPolicy Bypass -File .\scripts\package.ps1 ...)

  It needs, and checks for, these programs (nothing is installed for you; each missing one is named with the page to get it):
    - Git for Windows (https://git-scm.com/download/win): it brings bash and the small Unix tools the script uses. NOT the "bash.exe" of C:\Windows\System32: that one starts WSL.
    - The .NET 8 SDK (https://dotnet.microsoft.com/download/dotnet/8.0): it also builds the net7.0 and net48 layouts.
    - Python 3.8 or newer from https://www.python.org/downloads/ ("Add python.exe to PATH" ticked). The "python3" that opens the Microsoft Store is not Python.
    - Only when you sign: Java 11 or newer for the jsign routes (https://adoptium.net/), or the Windows SDK (signtool.exe) for the signtool route.
  Not needed: zip, unzip, sha256sum, WSL.

  HONEST NOTE: this script and scripts/package.sh have been run on Linux only; on Windows they have never been run by their authors. The GitHub workflow (.github/workflows/release.yml) is the route
  that needs no Windows build at all. If this script stops with a message you do not understand, copy the message: it names the step.
#>
[CmdletBinding()]
param(
  [switch]$Release,
  [string]$ManifestUrl = '',
  [switch]$RequireSigned,
  [switch]$CheckSigning,
  [switch]$NoBuild
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $root
$missing = @()

function Say([string]$state, [string]$what) { Write-Host ("{0,-8} {1}" -f $state, $what) }

# 1. Git for Windows' bash (never the WSL launcher in System32)
$bash = $null
foreach ($c in @("$env:ProgramFiles\Git\bin\bash.exe", "${env:ProgramFiles(x86)}\Git\bin\bash.exe", "$env:LOCALAPPDATA\Programs\Git\bin\bash.exe")) {
  if ($c -and (Test-Path $c)) { $bash = $c; break }
}
if (-not $bash) {
  $git = Get-Command git -ErrorAction SilentlyContinue
  if ($git) {
    $guess = Join-Path (Split-Path (Split-Path $git.Source)) 'bin\bash.exe'
    if (Test-Path $guess) { $bash = $guess }
  }
}
if ($bash) { Say 'OK' "bash of Git for Windows: $bash" } else { Say 'MISSING' 'Git for Windows (it brings bash): https://git-scm.com/download/win'; $missing += 'git' }

# 2. the .NET 8 SDK
$sdks = @()
try { $sdks = & dotnet --list-sdks 2>$null } catch { }
if ($sdks | Where-Object { $_ -match '^8\.' }) { Say 'OK' ".NET 8 SDK: $(($sdks | Where-Object { $_ -match '^8\.' } | Select-Object -Last 1))" }
else { Say 'MISSING' 'the .NET 8 SDK (not only the runtime): https://dotnet.microsoft.com/download/dotnet/8.0'; $missing += 'dotnet' }

# 3. a real Python 3.8+ (the Store stub answers with an error or opens the Store)
$pyOk = $false
foreach ($cmd in @(@('python3'), @('python'), @('py', '-3'))) {
  if (-not (Get-Command $cmd[0] -ErrorAction SilentlyContinue)) { continue }
  try {
    $args2 = @()
    if ($cmd.Count -gt 1) { $args2 += $cmd[1] }
    $args2 += @('-c', 'import sys; print(sys.version_info[0] * 100 + sys.version_info[1])')
    $v = & $cmd[0] @args2 2>$null
    if ($LASTEXITCODE -eq 0 -and [int]$v -ge 308) { $pyOk = $true; Say 'OK' "Python: $($cmd -join ' ') (version code $v)"; break }
  } catch { }
}
if (-not $pyOk) { Say 'MISSING' 'Python 3.8 or newer from https://www.python.org/downloads/ (tick "Add python.exe to PATH"; the Microsoft Store "python3" is not Python)'; $missing += 'python' }

# 4. signing tools, only for the route that is set
$route = $env:TERRA_SIGN_ROUTE
if ($route -eq 'jsign') {
  $java = Get-Command java -ErrorAction SilentlyContinue
  if ($java) { Say 'OK' "Java (for jsign): $($java.Source)" } else { Say 'MISSING' 'Java 11 or newer for the jsign route: https://adoptium.net/'; $missing += 'java' }
  if (-not $env:TERRA_SIGN_JSIGN -and -not (Get-Command jsign -ErrorAction SilentlyContinue)) { Say 'MISSING' 'jsign: download jsign-7.1.jar from https://github.com/ebourg/jsign/releases and set TERRA_SIGN_JSIGN="java -jar C:/path/jsign-7.1.jar"'; $missing += 'jsign' }
} elseif ($route -eq 'signtool') {
  $st = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -Last 1
  if ($st) { Say 'OK' "signtool: $($st.FullName)" } else { Say 'MISSING' 'signtool.exe: install the Windows SDK (https://developer.microsoft.com/windows/downloads/windows-sdk/)'; $missing += 'signtool' }
} elseif ($route -eq 'artifact-signing') {
  if (Get-Command sign -ErrorAction SilentlyContinue) { Say 'OK' 'the Microsoft sign tool' } else { Say 'MISSING' 'the sign tool: needs the .NET 10 SDK, then: dotnet tool install --global --prerelease sign'; $missing += 'sign' }
} elseif (-not $route -and -not $env:TERRA_SIGN_CMD) {
  Say 'NOTE' 'no signing route is set (TERRA_SIGN_ROUTE): the package will be UNSIGNED. See docs\SIGNING_SETUP.md.'
}

if ($missing.Count -gt 0) {
  Write-Host ''
  Write-Host "Not started: $($missing.Count) thing(s) missing (listed above). Install them, open a NEW PowerShell window (so that the PATH is read again), and run this script again." -ForegroundColor Yellow
  exit 3
}

# 5. run the build script with Git's bash (bin\bash.exe of Git for Windows puts its Unix tools on the PATH itself); the folder and the environment (TERRA_SIGN_* ...) are inherited
$argsList = @()
if ($Release) { $argsList += '--release' }
if ($ManifestUrl) { $argsList += @('--manifest-url', $ManifestUrl) }
if ($RequireSigned) { $argsList += '--require-signed' }
if ($CheckSigning) { $argsList += '--check-signing' }
if ($NoBuild) { $argsList += '--no-build' }
Write-Host ''
Write-Host "Running: scripts/package.sh $($argsList -join ' ')"
& $bash scripts/package.sh @argsList
exit $LASTEXITCODE
