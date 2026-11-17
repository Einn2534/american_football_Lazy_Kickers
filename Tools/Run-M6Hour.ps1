param([string]$BuildNumber='M6.3',[string]$ProfileTag=('M6H-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),[ValidateSet('Normal','Minimized')][string]$WindowStyle='Normal',[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M6\.\d+$' -or $ProfileTag -notmatch '^M6H-[0-9]{14}$'){throw 'Invalid validation identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$executable=Join-Path $taskRoot ('Builds\'+$BuildNumber+'-1.0.0\FootballIdle-1.0.0.exe')
$evidence=Join-Path $taskRoot ('Evidence\'+$BuildNumber+'-'+$ProfileTag)
if(Test-Path -LiteralPath $evidence){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $evidence | Out-Null
$screens=Join-Path $evidence 'screens';New-Item -ItemType Directory -Path $screens | Out-Null
$log=Join-Path $evidence 'player.log'
$arguments=@('-screen-width','1920','-screen-height','1080','-screen-fullscreen','0','-qaStart','-qaHour','-qaProfile',$ProfileTag,'-qaEvidenceDirectory',$screens,'-logFile',$log)
$process=Start-Process -FilePath $executable -ArgumentList $arguments -WindowStyle $WindowStyle -PassThru
$record=[ordered]@{build=$BuildNumber;profileTag=$ProfileTag;pid=$process.Id;startedUtc=[DateTime]::UtcNow.ToString('o');input='automatic new-game UI event, real time, normal values, no purchases';log=$log}
$record|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $evidence 'run-start.json') -Encoding utf8
Write-Output ('HOUR_PLAYER_STARTED pid='+$process.Id+' evidence='+$evidence)
$timer=[Diagnostics.Stopwatch]::StartNew();$last=''
while(-not $process.HasExited){
    Start-Sleep -Seconds 2;$process.Refresh()
    if(Test-Path -LiteralPath $log){$line=Get-Content -LiteralPath $log -Tail 3|Where-Object {$_ -match 'GAME_HEARTBEAT|QA_HOUR_REACHED|QA_FAILURE'}|Select-Object -Last 1;if($line -and $line -ne $last){Write-Output $line;$last=$line}}
    if($timer.Elapsed.TotalSeconds -gt 3900){$live=Get-Process -Id $process.Id -ErrorAction SilentlyContinue;if($live -and $live.Path -eq $executable){Stop-Process -Id $live.Id};throw 'Hour timeout; evidence retained'}
}
$process.WaitForExit();$record.exitCode=$process.ExitCode;$record.finishedUtc=[DateTime]::UtcNow.ToString('o')
$record|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $evidence 'run.json') -Encoding utf8
if($record.exitCode -ne 0){throw 'Player failed'}
$content=Get-Content -LiteralPath $log -Raw
if($content -match 'QA_FAILURE|QA_SETUP_FAILED|Exception:'){throw 'Hour validation failed; evidence retained'}
if($content -notmatch 'QA_HOUR_REACHED' -or -not (Test-Path -LiteralPath (Join-Path $screens 'hour-reached.json'))){throw 'Player exited before completing the actual hour; evidence retained, not passed'}
$match=[regex]::Match($content,'(?m)^PROFILE_PATH (.+)$');if(-not $match.Success){throw 'Missing profile path'}
$qaProfilePath=[IO.Path]::GetFullPath($match.Groups[1].Value.Trim())
$allowed=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData\LocalLow\LazyKickersProject\アメフト放置ゲーム\Verification'))+[IO.Path]::DirectorySeparatorChar
if(-not $qaProfilePath.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $qaProfilePath) -ne $ProfileTag){throw 'Unexpected profile path'}
$record.profile=$qaProfilePath
foreach($file in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $qaProfilePath $file) -Destination (Join-Path $evidence $file)}
$record.saveSha256=(Get-FileHash -LiteralPath (Join-Path $qaProfilePath 'save.json') -Algorithm SHA256).Hash
$record|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $evidence 'run.json') -Encoding utf8
Write-Output ('HOUR_PLAYER_EXIT code=0 evidence='+$evidence)
