param([string]$Executable = "$PSScriptRoot\..\build\publish\QuaziNote.exe")
$ErrorActionPreference = 'Stop'
if (Get-Process QuaziNote -ErrorAction SilentlyContinue) { throw 'Close QuaziNote before running the launch regression.' }
$settings = Join-Path $env:APPDATA 'QuaziNote\settings.json'
$backup = "$settings.launch-test-$(Get-Date -Format yyyyMMddHHmmss).bak"
$hadSettings = Test-Path -LiteralPath $settings
if ($hadSettings) { Copy-Item -LiteralPath $settings -Destination $backup }
$directory = Join-Path $env:TEMP "quazinote-launch-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $directory -Force | Out-Null
$owned = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()
function Start-Editor([string]$arguments = '') {
    $options = @{FilePath=$Executable; PassThru=$true; WindowStyle='Hidden'}
    if ($arguments) { $options.ArgumentList = $arguments }
    $process = Start-Process @options
    $owned.Add($process)
    return $process
}
function Read-Session([int]$count) {
    for ($i=0; $i -lt 100; $i++) {
        Start-Sleep -Milliseconds 100
        $value = Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json
        if ($value.Session.Count -eq $count) { return $value }
    }
    throw "Expected $count tabs, got $($value.Session.Count)."
}
try {
    $original = Join-Path $directory 'original file.txt'
    $requested = Join-Path $directory 'requested file.md'
    Set-Content -LiteralPath $original -Value 'disk original' -NoNewline
    Set-Content -LiteralPath $requested -Value 'requested' -NoNewline
    New-Item -ItemType Directory -Path (Split-Path $settings) -Force | Out-Null
    @{RestoreSession=$true;Session=@(
        @{FilePath=$original;DraftText='unsaved original';IsDirty=$true},
        @{DraftText='untitled draft';IsDirty=$true},
        @{DraftText='';IsDirty=$true}
    )} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $settings
    $primary = Start-Editor ('"' + $requested + '"')
    $state = Read-Session 4
    if ($state.Session[0].DraftText -ne 'unsaved original' -or $state.Session[2].DraftText -ne '') { throw 'Cold launch lost drafts.' }
    $secondary = Start-Editor ('"' + $original + '"')
    if (!$secondary.WaitForExit(15000) -or $secondary.ExitCode -ne 0) { throw "File forwarding failed: exited=$($secondary.HasExited), code=$($secondary.ExitCode), primaryExited=$($primary.HasExited)." }
    $direct = Start-Editor
    if (!$direct.WaitForExit(15000) -or $direct.ExitCode -ne 0) { throw 'Direct launch forwarding failed.' }
    $state = Read-Session 4
    $newWindow = Start-Editor '--new-window'
    if (!$newWindow.WaitForExit(15000) -or $newWindow.ExitCode -ne 0) { throw 'New window forwarding failed.' }
    $state = Read-Session 5
    $primary.Kill(); $primary.WaitForExit()
    $restarted = Start-Editor
    if (!$restarted.WaitForInputIdle(10000)) { throw 'Restart did not reach the message loop.' }
    for ($i=0; $i -lt 100 -and $restarted.MainWindowHandle -eq 0; $i++) {
        Start-Sleep -Milliseconds 100
        $restarted.Refresh()
    }
    $state = Read-Session 5
    if ($state.Session[0].DraftText -ne 'unsaved original' -or $state.Session[1].DraftText -ne 'untitled draft' -or $state.Session[2].DraftText -ne '') { throw 'Crash restart lost drafts.' }
    if ((Get-Content -LiteralPath $original -Raw) -ne 'disk original') { throw 'Original file was overwritten.' }
    if (!$restarted.CloseMainWindow() -or !$restarted.WaitForExit(10000)) { throw 'Window closure did not retain drafts without prompting.' }
    Write-Output 'PASS: cold file launch, forwarding, direct launch, new window, crash recovery, graceful close, and original-file preservation.'
}
finally {
    foreach ($process in $owned) {
        if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
        $process.Dispose()
    }
    if ($hadSettings) { Copy-Item -LiteralPath $backup -Destination $settings -Force }
    else { Remove-Item -LiteralPath $settings -ErrorAction SilentlyContinue }
    # Retain the backup and small fixture directory for inspection.
    Write-Output "Settings backup: $backup; fixtures: $directory"
}

