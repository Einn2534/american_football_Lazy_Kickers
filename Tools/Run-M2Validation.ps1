param([string]$BuildNumber='M2.1',[string]$ProfileTag=('M2-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M2\.\d+$' -or $ProfileTag -notmatch '^[a-zA-Z0-9][a-zA-Z0-9._-]{0,63}$'){throw 'Invalid validation identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$executable=Join-Path $taskRoot ('Builds\'+$BuildNumber+'-1.0.0\FootballIdle-1.0.0.exe')
$evidence=Join-Path $taskRoot ('Evidence\'+$BuildNumber+'-'+$ProfileTag)
if(Test-Path -LiteralPath $evidence){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $evidence | Out-Null
$phases=@()
foreach($mode in @('new','continue')) {
    $log=Join-Path $evidence ($mode+'-player.log')
    $screens=Join-Path $evidence ($mode+'-screens')
    New-Item -ItemType Directory -Path $screens | Out-Null
    $arguments=@('-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-qaM2','-qaProfile',$ProfileTag,'-qaEvidenceDirectory',$screens,'-logFile',$log)
    if($mode -eq 'new'){$arguments+='-qaStart'}else{$arguments+='-qaContinue'}
    $playerProcess=Start-Process -FilePath $executable -ArgumentList $arguments -WindowStyle Normal -PassThru
    $phase=[ordered]@{mode=$mode;pid=$playerProcess.Id;startedUtc=[DateTime]::UtcNow.ToString('o');input='automatic normal UI events';log=$log}
    Write-Output ('PLAYER_STARTED mode='+$mode+' pid='+$playerProcess.Id)
    $timer=[Diagnostics.Stopwatch]::StartNew();$lastReported=''
    while(-not $playerProcess.HasExited){
        Start-Sleep -Seconds 2;$playerProcess.Refresh()
        if(Test-Path -LiteralPath $log){
            $last=Get-Content -LiteralPath $log -Tail 5 | Where-Object {$_ -match 'PURCHASE |SAVE_SUCCESS |QA_FINAL_STATE|QA_INITIAL_STATE|QA_FAILURE|Exception:'} | Select-Object -Last 1
            if($last -and $last -ne $lastReported){Write-Output $last;$lastReported=$last}
        }
        if($timer.Elapsed.TotalSeconds -gt 180){
            $live=Get-Process -Id $playerProcess.Id -ErrorAction SilentlyContinue
            if($live -and $live.Path -eq $executable){Stop-Process -Id $live.Id}
            throw ('Validation timeout; evidence retained: '+$log)
        }
    }
    $playerProcess.WaitForExit();$phase.finishedUtc=[DateTime]::UtcNow.ToString('o');$phase.exitCode=$playerProcess.ExitCode
    if($phase.exitCode -ne 0){throw ('Player failed: '+$phase.exitCode)}
    $content=Get-Content -LiteralPath $log -Raw
    if($content -match 'QA_FAILURE|QA_SETUP_FAILED|Exception:'){throw ('Validation failed; inspect '+$log)}
    $profileLine=[regex]::Match($content,'(?m)^PROFILE_PATH (.+)$')
    if(-not $profileLine.Success){throw 'Player did not report profile path'}
    $profile=[IO.Path]::GetFullPath($profileLine.Groups[1].Value.Trim())
    $allowed=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData\LocalLow\LazyKickersProject\アメフト放置ゲーム\Verification'))+[IO.Path]::DirectorySeparatorChar
    if(-not $profile.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $profile) -ne $ProfileTag){throw 'Unexpected profile path'}
    $phase.profile=$profile
    $save=Join-Path $profile 'save.json';$backup=Join-Path $profile 'save.bak'
    Copy-Item -LiteralPath $save -Destination (Join-Path $evidence ($mode+'-save.json'))
    if(Test-Path -LiteralPath $backup){Copy-Item -LiteralPath $backup -Destination (Join-Path $evidence ($mode+'-save.bak'))}
    $phase.saveSha256=(Get-FileHash -LiteralPath $save -Algorithm SHA256).Hash
    $phases+=$phase
    [ordered]@{build=$BuildNumber;profileTag=$ProfileTag;phases=$phases}|ConvertTo-Json -Depth 6|Set-Content -Encoding utf8 (Join-Path $evidence 'run.json')
    Write-Output ('PLAYER_EXIT mode='+$mode+' code='+$phase.exitCode)
}
Write-Output ('EVIDENCE_DIRECTORY='+$evidence)
