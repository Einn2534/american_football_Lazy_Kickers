param([string]$BuildNumber='M4.1',[string]$ProfileTag=('M4-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M4\.\d+$' -or $ProfileTag -notmatch '^M4-[0-9]{14}$'){throw 'Invalid validation identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$executable=Join-Path $taskRoot ('Builds\'+$BuildNumber+'-1.0.0\FootballIdle-1.0.0.exe')
$evidence=Join-Path $taskRoot ('Evidence\'+$BuildNumber+'-'+$ProfileTag)
if(Test-Path -LiteralPath $evidence){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $evidence | Out-Null
$fixtureCode='LazyKickers.Editor.QaFixtures.CreatePassProfile("'+$ProfileTag+'");'
$fixture=unity command 'script eval' --code $fixtureCode --project-path $taskRoot --format json
$fixture | Set-Content -LiteralPath (Join-Path $evidence 'fixture-command.json') -Encoding utf8
if(-not ($fixture|ConvertFrom-Json).success){throw 'Fixture setup failed'}
$profile=Join-Path $env:USERPROFILE ('AppData\LocalLow\LazyKickersProject\アメフト放置ゲーム\Verification\'+$ProfileTag)
Copy-Item -LiteralPath (Join-Path $profile 'save.json') -Destination (Join-Path $evidence 'fixture-save.json')
Copy-Item -LiteralPath (Join-Path $profile 'fixture-origin.txt') -Destination $evidence
$log=Join-Path $evidence 'player.log';$screens=Join-Path $evidence 'screens'
New-Item -ItemType Directory -Path $screens | Out-Null
$arguments=@('-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-qaM4','-qaContinue','-qaProfile',$ProfileTag,'-qaEvidenceDirectory',$screens,'-logFile',$log)
$playerProcess=Start-Process -FilePath $executable -ArgumentList $arguments -WindowStyle Normal -PassThru
$record=[ordered]@{build=$BuildNumber;profileTag=$ProfileTag;pid=$playerProcess.Id;startedUtc=[DateTime]::UtcNow.ToString('o');input='automatic normal UI events';seed=1;fixture='predefined M4 roster and L1/L2 history; not a from-new playthrough';log=$log}
Write-Output ('PLAYER_STARTED pid='+$playerProcess.Id+' evidence='+$evidence)
$timer=[Diagnostics.Stopwatch]::StartNew();$lastReported=''
while(-not $playerProcess.HasExited){
    Start-Sleep -Seconds 2;$playerProcess.Refresh()
    if(Test-Path -LiteralPath $log){
        $last=Get-Content -LiteralPath $log -Tail 4 | Where-Object {$_ -match 'QA_M4_|SAVE_SUCCESS |QA_FAILURE|Exception:'} | Select-Object -Last 1
        if($last -and $last -ne $lastReported){Write-Output $last;$lastReported=$last}
    }
    if($timer.Elapsed.TotalSeconds -gt 240){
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
if(-not $profileLine.Success -or [IO.Path]::GetFullPath($profileLine.Groups[1].Value.Trim()) -ne [IO.Path]::GetFullPath($profile)){throw 'Unexpected profile path'}
$record.profile=$profile
foreach($name in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $profile $name) -Destination (Join-Path $evidence $name)}
$record.saveSha256=(Get-FileHash -LiteralPath (Join-Path $profile 'save.json') -Algorithm SHA256).Hash
$record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence 'run.json') -Encoding utf8
Write-Output ('PLAYER_EXIT code='+$record.exitCode+' evidence='+$evidence)
