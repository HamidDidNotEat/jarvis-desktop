# Makes the version to try: tools\release.ps1  ->  artifacts\JarvisDesktop\JarvisDesktop.exe
$ErrorActionPreference = 'Stop'; $app = Split-Path $PSScriptRoot -Parent; $to = Join-Path $app 'artifacts\JarvisDesktop'; $work = Join-Path ([IO.Path]::GetTempPath()) 'jarvis-release'
$exe = Join-Path $to 'JarvisDesktop.exe'; if (Test-Path $exe) { & $exe --quit; Start-Sleep 1 }          # a running copy would block its own files
dotnet build (Join-Path $app 'src\App\App.csproj') -c Release --artifacts-path $work -v q --nologo; if ($LASTEXITCODE) { throw 'The build failed' }
New-Item -ItemType Directory -Force $to | Out-Null; Get-ChildItem $to | Remove-Item -Recurse -Force
Copy-Item (Join-Path $work 'bin\App\release_win-x64\*') $to -Recurse -Exclude *.pdb, *.xml
'{0} files, {1:n1} MB in {2}' -f (Get-ChildItem $to -Recurse -File).Count, ((Get-ChildItem $to -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), $to
