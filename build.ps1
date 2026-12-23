# Builds bin\NeverseenCoop.dll.
#   .\build.ps1 -GameDir "C:\Program Files (x86)\Steam\steamapps\common\Swords & Souls Neverseen"
# Needs: the game with BepInEx 5 in it (the release zip contains it), and any .NET SDK from 6.0 up.
param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'Swords & Souls Neverseen_Data\Managed'
$core = Join-Path $GameDir 'BepInEx\core'
foreach ($p in $managed, $core) { if (-not (Test-Path -LiteralPath $p)) { throw "Not found: $p" } }
$obj = Join-Path $PSScriptRoot 'obj'
$bin = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $obj, $bin | Out-Null

$sdk = & dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]$') { throw 'No .NET SDK found.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"

# In its own process, because PowerShell cannot let go of a loaded library.
& (Get-Process -Id $PID).Path -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\tools\publicize.ps1" -In "$managed\Assembly-CSharp.dll" -Out "$obj\Assembly-CSharp.dll" -Core $core -Managed $managed
if ($LASTEXITCODE) { throw 'Could not prepare Assembly-CSharp.dll.' }

$options = '/noconfig', '/nostdlib+', '/nologo', '/utf8output', '/target:library', '/langversion:7.3', '/unsafe+', '/optimize+', '/deterministic', '/debug-', '/nowarn:1701,1702,1705,0436'
$options += "/out:`"$bin\NeverseenCoop.dll`""
$options += Get-ChildItem "$managed\*.dll" | Where-Object Name -ne 'Assembly-CSharp.dll' | ForEach-Object { "/r:`"$($_.FullName)`"" }
$options += "$obj\Assembly-CSharp.dll", "$core\BepInEx.dll", "$core\0Harmony.dll" | ForEach-Object { "/r:`"$_`"" }
$options += Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { "`"$($_.FullName)`"" }
# /noconfig only counts on the command line itself.
$options | Where-Object { $_ -ne '/noconfig' } | Set-Content -Encoding UTF8 "$obj\build.rsp"
& dotnet $csc /noconfig "@$obj\build.rsp"
if ($LASTEXITCODE) { throw 'The build failed.' }
Write-Host "Built $bin\NeverseenCoop.dll"
