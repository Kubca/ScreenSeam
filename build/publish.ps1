param([string]$Version = "")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$out = "$root\artifacts\ScreenSeam"
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
$common = @("-c", "Release", "-r", "win-x64", "--self-contained", "true", "-o", $out, "--nologo", "-v", "q", "-p:DebugType=none")
if ($Version) { $common += "-p:Version=$Version" }

foreach ($project in "ScreenSeam.Cli", "ScreenSeam.Lock", "ScreenSeam.Sound", "ScreenSeam", "ScreenSeam.Window") {
    dotnet publish "$root\src\$project" @common
    if ($LASTEXITCODE) { throw "$project was not built." }
}

$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$env:USERPROFILE\.nuget\packages" }
$runtime = (Get-Content "$out\ScreenSeam.runtimeconfig.json" -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks[0].version
$files = "$root\LICENSE", "$root\assets\brands\SOURCES.md",
    "$packages\microsoft.netcore.app.runtime.win-x64\$runtime\LICENSE.TXT",
    "$packages\microsoft.netcore.app.runtime.win-x64\$runtime\THIRD-PARTY-NOTICES.TXT",
    "$packages\microsoft.windowsdesktop.app.runtime.win-x64\$runtime\LICENSE"
$notice = ($files | ForEach-Object { Get-Content $_ -Raw -Encoding UTF8 }) -join "`r`n`r`n"
[IO.File]::WriteAllText("$out\NOTICE.txt", $notice)
$zip = "$root\artifacts\ScreenSeam-portable-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive "$out\*" $zip
"{0:N0} MB in {1}" -f ((Get-ChildItem $out -Recurse | Measure-Object Length -Sum).Sum / 1MB), $out
