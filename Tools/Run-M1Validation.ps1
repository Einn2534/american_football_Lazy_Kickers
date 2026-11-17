param([string]$BuildNumber = 'M1.5', [string]$RunId = '',[switch]$UserTimeAgreed)
$ErrorActionPreference = 'Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if ($BuildNumber -notmatch '^M1\.\d+$') { throw 'Expected an M1 build number' }
if (-not $RunId) { $RunId=$BuildNumber }
if ($RunId -notmatch '^[a-zA-Z0-9.-]+$') { throw 'Invalid run identifier' }
$taskRoot = Split-Path -Parent $PSScriptRoot
$evidenceDirectory = Join-Path $taskRoot ('Evidence\' + $RunId + '-screens')
$logPath = Join-Path $taskRoot ('Evidence\' + $RunId + '-player-10min.log')
$executable = Join-Path $taskRoot ('Builds\' + $BuildNumber + '-1.0.0\FootballIdle-1.0.0.exe')
if (-not (Test-Path -LiteralPath $executable)) { throw 'Validation Player not found' }
if (Test-Path -LiteralPath $logPath) { throw 'Existing run log must be preserved; select a new build or archive explicitly' }
New-Item -ItemType Directory -Path $evidenceDirectory -Force | Out-Null
$playerProcess = Start-Process -FilePath $executable -ArgumentList @('-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-qaStart','-qaEvidenceDirectory',$evidenceDirectory,'-logFile',$logPath) -WindowStyle Normal -PassThru
$runInfo = [ordered]@{build=$BuildNumber; runId=$RunId; pid=$playerProcess.Id; startedUtc=[DateTime]::UtcNow.ToString('o'); mode='real visible Player, automatic normal UI event, no clock acceleration'; log=$logPath}
$runInfo | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $taskRoot ('Evidence\' + $RunId + '-run.json'))
Write-Output ('PLAYER_STARTED pid=' + $playerProcess.Id + ' build=' + $BuildNumber)
while (-not $playerProcess.HasExited) {
    Start-Sleep -Seconds 5
    $playerProcess.Refresh()
    if (Test-Path -LiteralPath $logPath) {
        $last = Get-Content -LiteralPath $logPath -Tail 5 | Where-Object { $_ -match 'M1_FIRST_TD|M1_HEARTBEAT|FROM_NEW_GAME|M1_EXIT' } | Select-Object -Last 1
        if ($last -and $last -ne $lastReported) { Write-Output $last; $lastReported=$last }
    }
}
$playerProcess.WaitForExit()
$runInfo.finishedUtc=[DateTime]::UtcNow.ToString('o')
$runInfo.exitCode=$playerProcess.ExitCode
$runInfo | ConvertTo-Json | Set-Content -Encoding utf8 (Join-Path $taskRoot ('Evidence\' + $RunId + '-run.json'))
Write-Output ('PLAYER_EXIT code=' + $playerProcess.ExitCode)
