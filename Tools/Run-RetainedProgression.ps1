param([Parameter(Mandatory)][string]$SourcePolicy,[string]$BuildNumber='M7.16',[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
$taskRoot=Split-Path -Parent $PSScriptRoot
if($BuildNumber -notmatch '^M7\.\d+$'){throw 'Invalid build number'}
$taskSource=[IO.Path]::GetFullPath((Join-Path $taskRoot $SourcePolicy))
$taskAllowed=[IO.Path]::GetFullPath((Join-Path $taskRoot 'Evidence'))+[IO.Path]::DirectorySeparatorChar
if(-not $taskSource.StartsWith($taskAllowed,[StringComparison]::OrdinalIgnoreCase)){throw 'Source outside evidence'}
$taskVerified=Get-Content (Join-Path $taskSource 'verification.json') -Raw|ConvertFrom-Json
if(-not $taskVerified.pass -or $taskVerified.policy -notin @('run','pass','balanced') -or $taskVerified.PSObject.Properties.Name -notcontains 'smokeOnly' -or $taskVerified.smokeOnly -ne $false){throw 'Requires a verified full normal-value policy clear'}
python (Join-Path $taskRoot 'Tools/verify_policy_run.py') $taskSource
if($LASTEXITCODE -ne 0){throw 'Source policy evidence chain did not revalidate'}
$taskEarned=(Get-Content (Join-Path $taskSource 'save.json') -Raw|ConvertFrom-Json).payload
if($taskEarned.prestigeCount -ne 0 -or -not $taskEarned.champion -or -not $taskEarned.firstEndingSeen -or -not $taskEarned.seasonResultSeen){throw 'Source must be an earned initial champion after its ending'}
foreach($taskAchievement in (0..12|Where-Object {$_ -ne 10})){if(-not $taskEarned.achievements[$taskAchievement]){throw ('Source has an unmet prerequisite achievement '+$taskAchievement)}}
$taskProvenance=Get-Content (Join-Path $taskRoot ('Evidence/'+$BuildNumber+'-provenance.json')) -Raw|ConvertFrom-Json
if($taskProvenance.sourceBasis -notmatch '^Git commit ([0-9a-f]{40}) \(normalized blobs\)$'){throw 'Build requires a complete source commit'}
$taskSourceRef=$Matches[1]
$taskExe=Join-Path $taskRoot ('Builds/'+$BuildNumber+'-1.0.0/FootballIdle-1.0.0.exe')
$taskProfileRoot=Join-Path $env:USERPROFILE 'AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification'
Add-Type @'
using System;using System.Runtime.InteropServices;
public static class RetainedPlayerWindow {
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
}
'@
foreach($taskPhase in @('earned-100k','retained-seasons')){
    $taskTag='M5-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
    $taskProfile=Join-Path $taskProfileRoot $taskTag
    $taskEvidence=Join-Path $taskRoot ('Evidence/'+$BuildNumber+'-'+$taskPhase+'-'+$taskTag)
    if((Test-Path -LiteralPath $taskProfile) -or (Test-Path -LiteralPath $taskEvidence)){throw 'Existing data must be preserved'}
    New-Item -ItemType Directory -Path $taskProfile|Out-Null
    $taskScreens=Join-Path $taskEvidence 'screens';New-Item -ItemType Directory -Path $taskScreens|Out-Null
    $taskInitial=@{}
    $taskSourceRun=Get-Content (Join-Path $taskSource 'run.json') -Raw|ConvertFrom-Json
    if((Get-FileHash (Join-Path $taskSource 'save.json')).Hash -ne $taskSourceRun.saveSha256){throw 'Source financial save changed'}
    foreach($taskName in @('save.json','save.bak')){
        $taskFile=Join-Path $taskSource $taskName
        $taskExpectedHash=(Get-FileHash -LiteralPath $taskFile).Hash
        Copy-Item -LiteralPath $taskFile -Destination (Join-Path $taskProfile $taskName)
        Copy-Item -LiteralPath $taskFile -Destination (Join-Path $taskEvidence ('initial-'+$taskName))
        foreach($taskCopy in @($taskFile,(Join-Path $taskProfile $taskName),(Join-Path $taskEvidence ('initial-'+$taskName)))){
            if((Get-FileHash -LiteralPath $taskCopy).Hash -ne $taskExpectedHash){throw 'Source/copy evidence bytes differ'}
        }
        $taskInitial[$taskName]=$taskExpectedHash
    }
    git show ($taskSourceRef+':Assets/Resources/Data/game-config.json') | Set-Content (Join-Path $taskEvidence 'production-master.json') -Encoding utf8
    if($LASTEXITCODE -ne 0){throw 'Archived build master could not be read'}
    $taskLog=Join-Path $taskEvidence 'player.log'
    $taskFlags=@('-qaContinue','-qaProfile',$taskTag,'-qaEvidenceDirectory',$taskScreens,'-logFile',$taskLog)
    if($taskPhase -eq 'earned-100k'){$taskFlags+='-qaMilestoneContinue'}else{$taskFlags+=@('-qaM5','-qaShortLeagues','-qaM5Retained')}
    $taskPlayer=Start-Process -FilePath $taskExe -ArgumentList $taskFlags -WindowStyle Minimized -PassThru
    $taskTimer=[Diagnostics.Stopwatch]::StartNew();$taskIconic=$false
    while($taskTimer.Elapsed.TotalSeconds -lt 5 -and -not $taskPlayer.HasExited){
        $taskPlayer.Refresh()
        if($taskPlayer.MainWindowHandle -ne [IntPtr]::Zero){[void][RetainedPlayerWindow]::ShowWindow($taskPlayer.MainWindowHandle,6);$taskIconic=[RetainedPlayerWindow]::IsIconic($taskPlayer.MainWindowHandle);break}
        Start-Sleep -Milliseconds 50
    }
    $taskRecord=[ordered]@{build=$BuildNumber;phase=$taskPhase;profileTag=$taskTag;profile=$taskProfile;sourceEvidence=$taskSource;initialHashes=$taskInitial;pid=$taskPlayer.Id;initiallyMinimized=$taskIconic;startedUtc=[DateTime]::UtcNow.ToString('o');input='ordinary UI events; actual clock; byte-exact isolated copy of earned save';boundary=($taskPhase -eq 'retained-seasons')}
    $taskRecord|ConvertTo-Json -Depth 4|Set-Content (Join-Path $taskEvidence 'run-start.json')
    Write-Output ('RETAINED_PLAYER_STARTED phase='+$taskPhase+' pid='+$taskPlayer.Id+' evidence='+$taskEvidence)
    while(-not $taskPlayer.HasExited){
        Start-Sleep -Seconds 2;$taskPlayer.Refresh()
        if($taskTimer.Elapsed.TotalSeconds -gt 1300){
            $taskLive=Get-Process -Id $taskPlayer.Id -ErrorAction SilentlyContinue
            if($taskLive -and $taskLive.Path -eq $taskExe){Stop-Process -Id $taskLive.Id}
            throw 'Owned retained Player timeout; all evidence retained'
        }
    }
    $taskPlayer.WaitForExit();$taskRecord.exitCode=$taskPlayer.ExitCode;$taskRecord.hostElapsedSeconds=$taskTimer.Elapsed.TotalSeconds;$taskRecord.finishedUtc=[DateTime]::UtcNow.ToString('o')
    foreach($taskName in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $taskProfile $taskName) -Destination (Join-Path $taskEvidence $taskName)}
    $taskRecord.saveSha256=(Get-FileHash (Join-Path $taskEvidence 'save.json')).Hash
    $taskRecord|ConvertTo-Json -Depth 4|Set-Content (Join-Path $taskEvidence 'run.json')
    $taskLogText=Get-Content -LiteralPath $taskLog -Raw
    if($taskPlayer.ExitCode -ne 0 -or $taskLogText -match 'QA_FAILURE|Exception:' -or -not $taskIconic){throw 'Retained phase failed; inspect evidence'}
    $taskMarker=if($taskPhase -eq 'earned-100k'){'QA_MILESTONE_FIRST13_COMPLETE'}else{'QA_M5_RETAINED_ALL15'}
    if($taskLogText -notmatch $taskMarker){throw 'Required milestone not observed'}
    Write-Output ('RETAINED_PHASE_COMPLETE '+$taskEvidence)
    if($taskPhase -eq 'earned-100k'){$taskMilestoneEvidence=$taskEvidence}else{$taskSeasonEvidence=$taskEvidence}
    $taskSource=$taskEvidence
}
python (Join-Path $taskRoot 'Tools/verify_retained_progression.py') $taskMilestoneEvidence $taskSeasonEvidence
if($LASTEXITCODE -ne 0){throw 'Independent retained progression verification failed'}
