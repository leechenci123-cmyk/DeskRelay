$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
New-Item -ItemType Directory -Force bin | Out-Null
$common=@('/nologo','/platform:x64','/optimize+','/codepage:65001','/r:System.Management.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:Microsoft.CSharp.dll','src\Route.cs','src\Shell.cs','src\DeskRelay.cs')
& $compiler /target:exe /main:Tests /out:bin\Tests.exe @common tests\Tests.cs
if($LASTEXITCODE){throw 'Compilation failed'}
& .\bin\Tests.exe
if($LASTEXITCODE){throw 'Tests failed'}
& $compiler /target:winexe /win32icon:src\DeskRelay.ico /out:bin\DeskRelay.exe @common
if($LASTEXITCODE){throw 'Build failed'}
Get-FileHash bin\DeskRelay.exe
