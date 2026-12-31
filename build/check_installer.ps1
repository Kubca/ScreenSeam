param([Parameter(Mandatory)][string]$Setup)
$ErrorActionPreference = "Stop"
$log = "$env:TEMP\screenseam-setup.log"
$startEntry = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
if (-not (Test-Path $startEntry)) { New-Item $startEntry -Force | Out-Null }

function Assert-True($Value, [string]$Name) {
    if (-not $Value) { throw "Failed: $Name" }
    "OK  $Name"
}

function Start-Setup([string]$File, [string]$For = "/CURRENTUSER") {
    $process = Start-Process $File -ArgumentList "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", $For, "/LOG=`"$log`"" -PassThru -Wait
    Assert-True ($process.ExitCode -eq 0) "$(Split-Path $File -Leaf) finished"
}

function Wait-Until([scriptblock]$Ready, [int]$Seconds) {
    for ($i = 0; $i -lt $Seconds * 2 -and -not (& $Ready); $i++) { Start-Sleep -Milliseconds 500 }
    [bool](& $Ready)
}

$programs = "ScreenSeam", "ScreenSeamWindow", "ScreenSeamSound", "ScreenSeamLock"

Start-Setup (Resolve-Path $Setup)
$folder = "$env:LOCALAPPDATA\Programs\ScreenSeam"
$seam = "$folder\seam.exe"
Assert-True (Test-Path $seam) "files are in $folder"
Assert-True (Test-Path "$([Environment]::GetFolderPath('Programs'))\ScreenSeam.lnk") "start menu entry"

Start-Process "$folder\ScreenSeam.exe"
Start-Sleep 8
$status = (& $seam status --json | ConvertFrom-Json).data
$status | Format-List | Out-String
& $seam displays
Assert-True ($status.version) "answers over the command line"
Assert-True ($status.displays -ge 1) "sees a display"
Assert-True (Get-Process ScreenSeamWindow -ErrorAction SilentlyContinue) "window opened"

& $seam set sound.keep on
Assert-True (Wait-Until { Get-Process ScreenSeamSound -ErrorAction SilentlyContinue } 30) "the sound add-on starts"
& $seam set lockScreen.allDisplays on 2>$null
Assert-True ($LASTEXITCODE -ne 0) "the lock screen add-on refuses a folder anyone can write to"

New-ItemProperty $startEntry -Name ScreenSeam -Value "`"$folder\ScreenSeam.exe`" --quiet" -Force | Out-Null

Start-Setup (Resolve-Path $Setup)
Assert-True (-not (Get-Process $programs -ErrorAction SilentlyContinue)) "an update closes the running copy"

Start-Process "$folder\ScreenSeam.exe" -ArgumentList "--quiet"
Start-Sleep 4
Start-Setup "$folder\unins000.exe"
Start-Sleep 3
Assert-True (-not (Get-Process $programs -ErrorAction SilentlyContinue)) "nothing runs after removal"
Assert-True (-not (Test-Path "$folder\ScreenSeam.exe")) "files are gone"
Assert-True (-not (Get-ItemProperty $startEntry -ErrorAction SilentlyContinue).ScreenSeam) "start entry is gone"

$task = "ScreenSeam lock screen"
Start-Setup (Resolve-Path $Setup) "/ALLUSERS"
$folder = "$env:ProgramFiles\ScreenSeam"
Start-Process "$folder\ScreenSeam.exe" -ArgumentList "--quiet"
Start-Sleep 5
& "$folder\seam.exe" set lockScreen.allDisplays on
Assert-True (Get-ScheduledTask $task -ErrorAction SilentlyContinue) "the lock screen add-on is installed"
& "$folder\seam.exe" set lockScreen.allDisplays off
Assert-True (-not (Get-ScheduledTask $task -ErrorAction SilentlyContinue)) "the lock screen add-on is removed"
& "$folder\seam.exe" set lockScreen.allDisplays on
Start-Setup "$folder\unins000.exe" "/ALLUSERS"
Start-Sleep 3
Assert-True (-not (Get-ScheduledTask $task -ErrorAction SilentlyContinue)) "removing the program removes its task"
Assert-True (-not (Get-Process $programs -ErrorAction SilentlyContinue)) "nothing runs after removal for everyone"
