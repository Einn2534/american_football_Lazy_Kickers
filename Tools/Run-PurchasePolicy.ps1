param([string]$BuildNumber='M7.17',[ValidateSet('run','pass','balanced')][string]$Policy='balanced',[switch]$SmokeOnly,[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M[78]\.\d+$'){throw 'Invalid build identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$taskTag='Policy-'+$Policy+'-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$taskEvidence=Join-Path $taskRoot ('Evidence/'+$BuildNumber+'-'+$taskTag)
if(Test-Path -LiteralPath $taskEvidence){throw 'Existing evidence must be preserved'}
$taskScreens=Join-Path $taskEvidence 'screens';New-Item -ItemType Directory -Path $taskScreens|Out-Null
$taskExe=Join-Path $taskRoot ('Builds/'+$BuildNumber+'-1.0.0/FootballIdle-1.0.0.exe')
$taskLog=Join-Path $taskEvidence 'player.log'
$taskArgs=@('-qaStart','-qaPolicy',$Policy,'-qaBackground','-qaProfile',$taskTag,'-qaEvidenceDirectory',$taskScreens,'-logFile',$taskLog)
if($SmokeOnly){$taskArgs+='-qaPolicySmoke'}
Copy-Item -LiteralPath (Join-Path $taskRoot 'Assets/Resources/Data/game-config.json') -Destination (Join-Path $taskEvidence 'production-master.json')
$taskTimer=[Diagnostics.Stopwatch]::StartNew()
$taskPlayer=$null
$taskOwnedHandle=$null
try {
$taskPlayer=Start-Process -FilePath $taskExe -ArgumentList $taskArgs -WindowStyle Minimized -PassThru
# Keep the original process handle alive; never reacquire a process by PID for cleanup.
$taskOwnedHandle=$taskPlayer.SafeHandle
$taskRecord=[ordered]@{build=$BuildNumber;policy=$Policy;profileTag=$taskTag;pid=$taskPlayer.Id;smokeOnly=[bool]$SmokeOnly;seed=1;startedUtc=[DateTime]::UtcNow.ToString('o');input='ordinary UI events; real time; no cheer or offline rewards; all tutorials skipped; muted through settings';decisionSeconds=30;maxPurchasesPerVisit=5}
$taskRecord|ConvertTo-Json|Set-Content (Join-Path $taskEvidence 'run-start.json')
Write-Output ('POLICY_PLAYER_STARTED policy='+$Policy+' pid='+$taskPlayer.Id+' evidence='+$taskEvidence)
$taskLast=''
while(-not $taskPlayer.HasExited){
    Start-Sleep -Seconds 2;$taskPlayer.Refresh()
    if(Test-Path -LiteralPath $taskLog){
        $taskLine=Get-Content -LiteralPath $taskLog -Tail 8|Where-Object {$_ -match 'QA_POLICY_HEARTBEAT|QA_POLICY_LEAGUE|QA_POLICY_COMPLETE|QA_FAILURE|Exception:'}|Select-Object -Last 1
        if($taskLine -and $taskLine -ne $taskLast){Write-Output $taskLine;$taskLast=$taskLine}
    }
    if($taskTimer.Elapsed.TotalSeconds -gt $(if($SmokeOnly){180}else{12*3600+60})){
        throw 'Owned policy run timed out; all evidence retained'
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
$taskRecord|ConvertTo-Json|Set-Content (Join-Path $taskEvidence 'run.json')
if($taskRecord.exitCode -ne 0 -or $taskContent -match 'QA_FAILURE|Exception:' -or $taskContent -notmatch 'QA_POLICY_COMPLETE .* failures=0 unscriptedInputs=0'){throw 'Policy run failed; all evidence retained'}
$taskResult=Get-Content (Join-Path $taskScreens 'policy-result.json') -Raw|ConvertFrom-Json
if(-not $SmokeOnly -and (-not $taskResult.champion -or -not $taskResult.endingSeen)){throw 'Policy did not reach its first championship/ending'}
python (Join-Path $taskRoot 'Tools/verify_policy_run.py') $taskEvidence
if($LASTEXITCODE -ne 0){throw 'Independent policy evidence verification failed'}
Write-Output ('POLICY_SCENARIO_PASS smokeOnly='+[bool]$SmokeOnly+' evidence='+$taskEvidence)

} finally {
    if($null -ne $taskPlayer){
        try {
            if(-not $taskPlayer.HasExited){
                $taskPlayer.Kill()
                if(-not $taskPlayer.WaitForExit(5000)){throw 'Owned Player did not exit after cleanup; evidence retained'}
            }
        } finally {
            # Process.Dispose closes its cached original handle after the exit check.
            $taskPlayer.Dispose()
        }
    }
    [GC]::KeepAlive($taskOwnedHandle)
}
