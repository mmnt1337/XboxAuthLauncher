$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'XboxAuthLauncher.csproj'
$release = Join-Path (Split-Path $PSScriptRoot -Parent) 'release'
$scratch = Join-Path (Split-Path $PSScriptRoot -Parent) 'work\build'
$free = [System.IO.DriveInfo]::new([System.IO.Path]::GetPathRoot($scratch)).AvailableFreeSpace
if ($free -lt 11GB) { throw 'Need at least 11 GiB free on the build drive before publishing.' }
& dotnet publish $project -c Release -o $release "-p:BaseIntermediateOutputPath=$scratch\obj\" "-p:BaseOutputPath=$scratch\bin\" -p:RestoreLockedMode=true -warnaserror --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
$report = Join-Path $scratch 'self-test.txt'
$test = Start-Process -FilePath (Join-Path $release 'XboxAuthLauncher.exe') -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput $report
Get-Content -LiteralPath $report
if ($test.ExitCode -ne 0) { throw 'Authentication boundary checks failed.' }
Get-FileHash -LiteralPath (Join-Path $release 'XboxAuthLauncher.exe') -Algorithm SHA256
