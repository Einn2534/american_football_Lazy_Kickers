param([Parameter(Mandatory)][string]$SourcePolicy,[string]$BuildNumber='M7.15')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path -Parent $PSScriptRoot
if($BuildNumber -notmatch '^M7\.\d+$'){throw 'Invalid build number'}
$taskSource=[IO.Path]::GetFullPath((Join-Path $taskRoot $SourcePolicy))
$taskAllowed=[IO.Path]::GetFullPath((Join-Path $taskRoot 'Evidence'))+[IO.Path]::DirectorySeparatorChar
if(-not $taskSource.StartsWith($taskAllowed,[StringComparison]::OrdinalIgnoreCase)){throw 'Source outside evidence'}
$taskVerified=Get-Content (Join-Path $taskSource 'verification.json') -Raw|ConvertFrom-Json
if(-not $taskVerified.pass -or $taskVerified.smokeOnly){throw 'Requires a verified full normal-value policy clear'}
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
    foreach($taskName in @('save.json','save.bak')){
        $taskFile=Join-Path $taskSource $taskName
        Copy-Item -LiteralPath $taskFile -Destination (Join-Path $taskProfile $taskName)
        Copy-Item -LiteralPath $taskFile -Destination (Join-Path $taskEvidence ('initial-'+$taskName))
        $taskInitial[$taskName]=(Get-FileHash -LiteralPath $taskFile).Hash
    }
    Copy-Item -LiteralPath (Join-Path $taskRoot 'Assets/Resources/Data/game-config.json') -Destination (Join-Path $taskEvidence 'production-master.json')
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
    $taskSource=$taskEvidence
}
