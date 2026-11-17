param([string]$BuildNumber='M7.20',[switch]$MemoryOnly,[switch]$CategoryCounters,[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M[78]\.\d+$'){throw 'Invalid build identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$taskTag='M7Menu-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$taskEvidence=Join-Path $taskRoot ('Evidence/'+$BuildNumber+'-Performance-'+$taskTag)
if(Test-Path -LiteralPath $taskEvidence){throw 'Existing evidence must be preserved'}
$taskScreens=Join-Path $taskEvidence 'screens';New-Item -ItemType Directory -Path $taskScreens|Out-Null
$taskCode=(Get-Content (Join-Path $taskRoot 'Tools/create-max-ui-fixture.cs') -Raw).Replace('__PROFILE_TAG__',$taskTag)
unity command 'script eval' --code $taskCode --project-path $taskRoot --format json | Set-Content (Join-Path $taskEvidence 'fixture-command.json')
if($LASTEXITCODE -ne 0){throw 'Workload fixture failed'}
Copy-Item -LiteralPath (Join-Path $taskRoot ('Evidence/'+$taskTag+'-max-ui-fixture.json')) -Destination (Join-Path $taskEvidence 'workload-fixture.json')
Copy-Item -LiteralPath (Join-Path $taskRoot 'Assets/Resources/Data/game-config.json') -Destination (Join-Path $taskEvidence 'production-master.json')
Copy-Item -LiteralPath (Join-Path $taskRoot 'Evidence/reference-pc.json') -Destination (Join-Path $taskEvidence 'reference-pc.json')
$taskExe=Join-Path $taskRoot ('Builds/'+$BuildNumber+'-1.0.0/FootballIdle-1.0.0.exe');$taskLog=Join-Path $taskEvidence 'player.log'
$taskTimer=[Diagnostics.Stopwatch]::StartNew()
$taskArgs=@('-screen-width','1920','-screen-height','1080','-screen-fullscreen','0','-qaContinue','-qaPerformance','-qaProfile',$taskTag,'-qaEvidenceDirectory',$taskScreens,'-logFile',$taskLog)
if($MemoryOnly){$taskArgs+='-qaMemoryOnly'}
if($CategoryCounters){$taskArgs+='-qaMemoryCategories'}
$taskStyle=if($MemoryOnly){'Minimized'}else{'Normal'}
$taskPlayer=$null
$taskOwnedHandle=$null
try {
$taskPlayer=Start-Process -FilePath $taskExe -ArgumentList $taskArgs -WindowStyle $taskStyle -PassThru
$taskOwnedHandle=$taskPlayer.SafeHandle
$taskOtherPlayers=@(Get-Process -Name 'FootballIdle-1.0.0' -ErrorAction SilentlyContinue|Where-Object {$_.Id -ne $taskPlayer.Id}|Select-Object Id,Path)
$taskRecord=[ordered]@{build=$BuildNumber;memoryOnly=[bool]$MemoryOnly;categoryCounters=[bool]$CategoryCounters;profileTag=$taskTag;pid=$taskPlayer.Id;startedUtc=[DateTime]::UtcNow.ToString('o');otherPlayers=$taskOtherPlayers;input='ordinary UI events for close/resume/ending/exit; actual 60s warmup, 600s frame window, >=3600s active workload; no simulated clock';seed=1}
$taskRecord|ConvertTo-Json -Depth 4|Set-Content (Join-Path $taskEvidence 'run-start.json')
Write-Output ('PERFORMANCE_PLAYER_STARTED pid='+$taskPlayer.Id+' evidence='+$taskEvidence)
$taskLast='';$taskFailureAt=$null
while(-not $taskPlayer.HasExited){
    Start-Sleep -Seconds 2;$taskPlayer.Refresh()
    if(Test-Path -LiteralPath $taskLog){
        $taskSnapshot=Get-Content -LiteralPath $taskLog -Raw
        $taskLine=Get-Content -LiteralPath $taskLog -Tail 8|Where-Object {$_ -match 'QA_PERFORMANCE_BEGIN|QA_PERFORMANCE_TEN_MINUTES|QA_PERFORMANCE_MEMORY|QA_PERFORMANCE_COMPLETE|QA_FAILURE|Exception:'}|Select-Object -Last 1
        if($taskLine -and $taskLine -ne $taskLast){Write-Output $taskLine;$taskLast=$taskLine}
        if($taskSnapshot -match 'QA_FAILURE|Exception:|QA_PERFORMANCE_PREPARATION_FAILED' -and $null -eq $taskFailureAt){$taskFailureAt=$taskTimer.Elapsed.TotalSeconds}
    }
    if($null -ne $taskFailureAt -and $taskTimer.Elapsed.TotalSeconds-$taskFailureAt -gt 10){
        if(-not $taskPlayer.HasExited){$taskPlayer.Kill();$taskRecord.terminatedAfterFailure=$true}
        break
    }
    if($taskTimer.Elapsed.TotalSeconds -gt 4500){
        throw 'Owned performance measurement timed out; all evidence retained'
    }
}
$taskPlayer.WaitForExit();$taskRecord.exitCode=$taskPlayer.ExitCode;$taskRecord.finishedUtc=[DateTime]::UtcNow.ToString('o');$taskRecord.hostElapsedSeconds=$taskTimer.Elapsed.TotalSeconds
$taskContent=Get-Content -LiteralPath $taskLog -Raw
$taskMatch=[regex]::Match($taskContent,'(?m)^PROFILE_PATH (.+)$')
if($taskMatch.Success){
    $taskProfile=[IO.Path]::GetFullPath($taskMatch.Groups[1].Value.Trim())
    $taskAllowed=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification'))+[IO.Path]::DirectorySeparatorChar
    if(-not $taskProfile.StartsWith($taskAllowed,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $taskProfile) -ne $taskTag){throw 'Unexpected profile path'}
    foreach($taskFile in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $taskProfile $taskFile) -Destination (Join-Path $taskEvidence $taskFile)}
    $taskRecord.profile=$taskProfile;$taskRecord.saveSha256=(Get-FileHash -LiteralPath (Join-Path $taskEvidence 'save.json')).Hash
}
$taskRecord|ConvertTo-Json -Depth 4|Set-Content (Join-Path $taskEvidence 'run.json')
if($taskRecord.exitCode -ne 0 -or $taskContent -match 'QA_FAILURE|Exception:' -or $taskContent -notmatch 'QA_PERFORMANCE_COMPLETE failures=0'){throw 'Performance workload did not complete; partial evidence retained'}
& (Join-Path $taskRoot '.qa-venv311/Scripts/python.exe') (Join-Path $taskRoot 'Tools/verify_performance_run.py') $taskEvidence
if($LASTEXITCODE -ne 0){throw 'Independent performance verification did not pass'}
Write-Output ('PERFORMANCE_SCOPE_PASS memoryOnly='+[bool]$MemoryOnly+' evidence='+$taskEvidence)

} finally {
    if($null -ne $taskPlayer){
        try {
            if(-not $taskPlayer.HasExited){
                $taskPlayer.Kill()
                if(-not $taskPlayer.WaitForExit(5000)){throw 'Owned Player did not exit after cleanup; evidence retained'}
            }
        } finally {$taskPlayer.Dispose()}
    }
    [GC]::KeepAlive($taskOwnedHandle)
}
