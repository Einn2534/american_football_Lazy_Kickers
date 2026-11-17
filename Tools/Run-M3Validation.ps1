param([string]$BuildNumber='M3.2',[string]$ProfileTag=('M3-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M3\.\d+$' -or $ProfileTag -notmatch '^[a-zA-Z0-9][a-zA-Z0-9._-]{0,63}$'){throw 'Invalid validation identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$executable=Join-Path $taskRoot ('Builds\'+$BuildNumber+'-1.0.0\FootballIdle-1.0.0.exe')
$evidence=Join-Path $taskRoot ('Evidence\'+$BuildNumber+'-'+$ProfileTag)
if(Test-Path -LiteralPath $evidence){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $evidence | Out-Null
$log=Join-Path $evidence 'player.log';$screens=Join-Path $evidence 'screens'
New-Item -ItemType Directory -Path $screens | Out-Null
$arguments=@('-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-qaM3','-qaStart','-qaProfile',$ProfileTag,'-qaEvidenceDirectory',$screens,'-logFile',$log)
$playerProcess=Start-Process -FilePath $executable -ArgumentList $arguments -WindowStyle Normal -PassThru
$record=[ordered]@{build=$BuildNumber;profileTag=$ProfileTag;pid=$playerProcess.Id;startedUtc=[DateTime]::UtcNow.ToString('o');input='automatic normal UI events';seed=1;log=$log}
Write-Output ('PLAYER_STARTED pid='+$playerProcess.Id+' evidence='+$evidence)
$timer=[Diagnostics.Stopwatch]::StartNew();$lastReported=''
while(-not $playerProcess.HasExited){
    Start-Sleep -Seconds 2;$playerProcess.Refresh()
    if(Test-Path -LiteralPath $log){
        $last=Get-Content -LiteralPath $log -Tail 4 | Where-Object {$_ -match 'PURCHASE |SAVE_SUCCESS |QA_M3_|QA_FAILURE|Exception:'} | Select-Object -Last 1
        if($last -and $last -ne $lastReported){Write-Output $last;$lastReported=$last}
    }
    if($timer.Elapsed.TotalSeconds -gt 650){
        $live=Get-Process -Id $playerProcess.Id -ErrorAction SilentlyContinue
        if($live -and $live.Path -eq $executable){Stop-Process -Id $live.Id}
        throw ('Validation timeout; evidence retained: '+$log)
    }
}
$playerProcess.WaitForExit();$record.finishedUtc=[DateTime]::UtcNow.ToString('o');$record.exitCode=$playerProcess.ExitCode
$record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence 'run.json') -Encoding utf8
if($record.exitCode -ne 0){throw ('Player failed: '+$record.exitCode)}
$content=Get-Content -LiteralPath $log -Raw
if($content -match 'QA_FAILURE|QA_SETUP_FAILED|Exception:'){throw ('Validation failed; inspect '+$log)}
$profileLine=[regex]::Match($content,'(?m)^PROFILE_PATH (.+)$')
if(-not $profileLine.Success){throw 'Player did not report profile path'}
$profile=[IO.Path]::GetFullPath($profileLine.Groups[1].Value.Trim())
$allowed=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData\LocalLow\LazyKickersProject\アメフト放置ゲーム\Verification'))+[IO.Path]::DirectorySeparatorChar
if(-not $profile.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $profile) -ne $ProfileTag){throw 'Unexpected profile path'}
$record.profile=$profile
foreach($name in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $profile $name) -Destination (Join-Path $evidence $name)}
$record.saveSha256=(Get-FileHash -LiteralPath (Join-Path $profile 'save.json') -Algorithm SHA256).Hash
$record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence 'run.json') -Encoding utf8
Write-Output ('PLAYER_EXIT code='+$record.exitCode+' evidence='+$evidence)
