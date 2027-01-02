# Makes the version to use:  tools\release.ps1        ->  artifacts\JarvisDesktop\JarvisDesktop.exe
#                            tools\release.ps1 -Vm    ->  also artifacts\JarvisDesktop-<version>-VM.zip, with its own copy of .NET, for a PC that has none
param([switch]$Vm)
$ErrorActionPreference = 'Stop'; $app = Split-Path $PSScriptRoot -Parent; $to = Join-Path $app 'artifacts\JarvisDesktop'; $work = Join-Path ([IO.Path]::GetTempPath()) 'jarvis-release'
$exe = Join-Path $to 'JarvisDesktop.exe'; if (Test-Path $exe) { & $exe --quit; Start-Sleep 1 }          # a running copy would block its own files
dotnet publish (Join-Path $app 'src\App\App.csproj') -c Release --artifacts-path $work -v q --nologo; if ($LASTEXITCODE) { throw 'The build failed' }
New-Item -ItemType Directory -Force $to | Out-Null; Get-ChildItem $to | Remove-Item -Recurse -Force
Copy-Item (Join-Path $work 'publish\App\release_win-x64\*') $to -Recurse -Exclude *.pdb, *.xml; Copy-Item (Join-Path $app 'LICENSE') (Join-Path $to 'LICENSE.txt')
function Size($folder) { '{0} files, {1:n1} MB' -f (Get-ChildItem $folder -Recurse -File).Count, ((Get-ChildItem $folder -Recurse -File | Measure-Object Length -Sum).Sum / 1MB) }
"$(Size $to) in $to"
if ($Vm) {
    # .NET is Microsoft's, free to pass on (MIT license, its text goes along)
    $net = "$env:ProgramFiles\dotnet"; $version = Get-ChildItem "$net\shared\Microsoft.NETCore.App" | Where-Object Name -like '10.0.*' | Sort-Object { [version]$_.Name } | Select-Object -Last 1 -ExpandProperty Name
    $name = 'JarvisDesktop-' + ((Get-Item $exe).VersionInfo.ProductVersion -replace '\+.*')      # the version is in the name of the zip and of the folder in it, so that two of them are never mixed up
    $box = Join-Path $app "artifacts\Vm\$name"; if (Test-Path (Split-Path $box)) { Remove-Item (Split-Path $box) -Recurse -Force }; New-Item -ItemType Directory -Force $box | Out-Null; Copy-Item "$to\*" $box -Recurse
    foreach ($part in "host\fxr\$version", "shared\Microsoft.NETCore.App\$version") { New-Item -ItemType Directory -Force "$box\runtime\$part" | Out-Null; Copy-Item "$net\$part\*" "$box\runtime\$part" -Recurse }
    Copy-Item "$net\LICENSE.txt", "$net\ThirdPartyNotices.txt" "$box\runtime"
    $zip = Join-Path $app "artifacts\$name-VM.zip"; if (Test-Path $zip) { Remove-Item $zip }; Compress-Archive -Path $box -DestinationPath $zip; "$(Size $box) for the VM, .NET $version inside, {0:n1} MB as $zip" -f ((Get-Item $zip).Length / 1MB)
}
