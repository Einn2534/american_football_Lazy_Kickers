param([string]$BuildNumber='M6.2',[string]$RunTag=('M6-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),[switch]$Ui150,[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M[678]\.\d+$' -or $RunTag -notmatch '^M6-[0-9]{14}$'){throw 'Invalid validation identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$executable=Join-Path $taskRoot ('Builds\'+$BuildNumber+'-1.0.0\FootballIdle-1.0.0.exe')
$evidence=Join-Path $taskRoot ('Evidence\'+$BuildNumber+'-'+$RunTag)
if(Test-Path -LiteralPath $evidence){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $evidence | Out-Null
$profileRoot=Join-Path $env:USERPROFILE 'AppData\LocalLow\LazyKickersProject\アメフト放置ゲーム\Verification'
$records=@()
function New-Fixture([string]$mode){
    $tag='M6-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
    $code='LazyKickers.Editor.QaFixtures.CreateOfflineProfile("'+$tag+'","'+$mode+'");'
    $answer=unity command 'script eval' --code $code --project-path $taskRoot --format json
    $answer | Set-Content -LiteralPath (Join-Path $evidence ('fixture-'+$mode+'-'+$tag+'.json')) -Encoding utf8
    if(-not ($answer|ConvertFrom-Json).success){throw 'Fixture creation failed'}
    return $tag
}
function Start-Phase([string]$name,[string]$tag,[string[]]$flags){
    $phaseDirectory=Join-Path $evidence $name
    if(Test-Path -LiteralPath $phaseDirectory){throw 'Existing phase evidence must be preserved'}
    New-Item -ItemType Directory -Path $phaseDirectory | Out-Null
    $screens=Join-Path $phaseDirectory 'screens';New-Item -ItemType Directory -Path $screens | Out-Null
    $qaProfilePath=Join-Path $profileRoot $tag;$initial=@{}
    foreach($file in @('save.json','save.bak','fixture-valid-save.json','fixture-origin.txt')){
        $source=Join-Path $qaProfilePath $file
        if(Test-Path -LiteralPath $source){Copy-Item -LiteralPath $source -Destination (Join-Path $phaseDirectory ('initial-'+$file));$initial[$file]=(Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash}
    }
    $log=Join-Path $phaseDirectory 'player.log'
    $arguments=@('-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-qaM6','-qaProfile',$tag,'-qaEvidenceDirectory',$screens,'-logFile',$log)+$flags
    if($Ui150 -and $name -ne 'duplicate'){
        $arguments+='-qaUi150Title'
        if('-qaInspectTitle' -notin $arguments){$arguments+=@('-qaInspectTitle','-qaContinueAfterInspect')}
    }
    $process=Start-Process -FilePath $executable -ArgumentList $arguments -WindowStyle Normal -PassThru
    $record=[ordered]@{name=$name;build=$BuildNumber;profileTag=$tag;profile=$qaProfilePath;pid=$process.Id;startedUtc=[DateTime]::UtcNow.ToString('o');input='automatic normal UI events; isolated boundary fixture';initialHashes=$initial;log=$log}
    Write-Host ('PLAYER_STARTED phase='+$name+' pid='+$process.Id)
    return @{process=$process;record=$record;directory=$phaseDirectory}
}
function Finish-Phase($phase){
    $process=$phase.process;$timer=[Diagnostics.Stopwatch]::StartNew()
    while(-not $process.HasExited){
        Start-Sleep -Seconds 1;$process.Refresh()
        if($timer.Elapsed.TotalSeconds -gt 180){
            $live=Get-Process -Id $process.Id -ErrorAction SilentlyContinue
            if($live -and $live.Path -eq $executable){Stop-Process -Id $live.Id}
            throw ('Player timeout; evidence retained '+$phase.record.log)
        }
    }
    $process.WaitForExit();$phase.record.finishedUtc=[DateTime]::UtcNow.ToString('o');$phase.record.exitCode=$process.ExitCode
    $phase.record.finalHashes=@{}
    foreach($file in @('save.json','save.bak')){
        $source=Join-Path $phase.record.profile $file
        if(Test-Path -LiteralPath $source){Copy-Item -LiteralPath $source -Destination (Join-Path $phase.directory ('final-'+$file));$phase.record.finalHashes[$file]=(Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash}
    }
    $archives=Get-ChildItem -LiteralPath $phase.record.profile -Filter 'preserved-*.json'
    if($archives){$target=Join-Path $phase.directory 'archives';New-Item -ItemType Directory -Path $target|Out-Null;foreach($archive in $archives){Copy-Item -LiteralPath $archive.FullName -Destination $target}}
    $phase.record|ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $phase.directory 'run.json') -Encoding utf8
    if($process.ExitCode -ne 0){throw ('Player failed '+$phase.record.name)}
    $content=Get-Content -LiteralPath $phase.record.log -Raw
    if($content -match 'QA_FAILURE|QA_SETUP_FAILED|Exception:'){throw ('Validation failed; inspect '+$phase.record.log)}
    Write-Host ('PLAYER_EXIT phase='+$phase.record.name+' code=0')
    return $phase.record
}
$cap=New-Fixture 'cap'
$primary=Start-Phase 'cap' $cap @('-qaContinue')
$startup=[Diagnostics.Stopwatch]::StartNew()
while(-not ((Test-Path -LiteralPath $primary.record.log) -and (Select-String -LiteralPath $primary.record.log -Pattern 'GAME_SESSION' -Quiet))){
    Start-Sleep -Milliseconds 250;if($startup.Elapsed.TotalSeconds -gt 30){throw 'Primary lock was not acquired in time'}
}
$duplicate=Start-Phase 'duplicate' $cap @('-qaContinue','-qaInspectTitle')
$records+=Finish-Phase $duplicate
$records+=Finish-Phase $primary
$records+=Finish-Phase (Start-Phase 'repeat' $cap @('-qaContinue'))
foreach($mode in @('retry','rollback','corrupt','future','both-corrupt')){
    $tag=New-Fixture $mode;$flags=@('-qaContinue')
    if($mode -eq 'retry'){$flags+='-qaM6ExpectFailure'}
    if($mode -eq 'corrupt'){$flags+=@('-qaInspectTitle','-qaContinueAfterInspect')}
    if($mode -in @('future','both-corrupt')){$flags+='-qaInspectTitle'}
    $records+=Finish-Phase (Start-Phase $mode $tag $flags)
}
$reset=New-Fixture 'future'
$records+=Finish-Phase (Start-Phase 'reset-future' $reset @('-qaContinue','-qaInspectTitle','-qaConfirmReset'))
$wake=New-Fixture 'cap'
$records+=Finish-Phase (Start-Phase 'wake-quit' $wake @('-qaContinue','-qaM6WakeQuit'))
[ordered]@{build=$BuildNumber;runTag=$RunTag;records=$records}|ConvertTo-Json -Depth 7|Set-Content -LiteralPath (Join-Path $evidence 'run.json') -Encoding utf8
Write-Output ('EVIDENCE_DIRECTORY='+$evidence)
