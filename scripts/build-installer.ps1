param()
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "No $csc (.NET Framework 4 compiler)." }
$out = Join-Path $repo 'target\installer'
New-Item -ItemType Directory -Force $out | Out-Null
$exe = Join-Path $out 'unVItect-Setup.exe'
& $csc -nologo -target:winexe -platform:x64 -optimize+ "-out:$exe" -r:System.dll -r:System.Drawing.dll -r:System.Net.Http.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Windows.Forms.dll (Join-Path $repo 'installer\UnVItectInstaller.cs')
if ($LASTEXITCODE -ne 0) { throw 'unVItect-Setup.exe did not compile' }
Copy-Item $exe (Join-Path $repo 'unVItect-Setup.exe') -Force
"built $exe (and synced unVItect-Setup.exe)"
