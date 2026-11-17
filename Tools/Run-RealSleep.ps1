param([string]$BuildNumber='M7.17',[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'OS sleep is disabled until a time has been agreed with the user who is using this PC'}
$taskRoot=Split-Path -Parent $PSScriptRoot
if($BuildNumber -notmatch '^M7\.\d+$'){throw 'Invalid build'}
if([Diagnostics.Process]::GetProcessesByName('FootballIdle-1.0.0').Count){throw 'Other Player measurements must finish before OS sleep'}
$taskStamp=[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$taskEvidence=Join-Path $taskRoot ('Evidence/'+$BuildNumber+'-RealSleep-'+$taskStamp)
if(Test-Path -LiteralPath $taskEvidence){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $taskEvidence|Out-Null
[ordered]@{recordedUtc=[DateTime]::UtcNow.ToString('o');gitRef=(git -C $taskRoot rev-parse HEAD);powershell=$PSVersionTable.PSVersion.ToString();runnerSha256=(Get-FileHash -LiteralPath $PSCommandPath).Hash;nativeSha256=(Get-FileHash -LiteralPath (Join-Path $taskRoot 'Tools/RealSleepNative.cs')).Hash}|ConvertTo-Json|Set-Content (Join-Path $taskEvidence 'tool-identity.json')
Copy-Item -LiteralPath (Join-Path $taskRoot 'Evidence/reference-pc.json') -Destination (Join-Path $taskEvidence 'reference-pc.json')
$taskExe=Join-Path $taskRoot ('Builds/'+$BuildNumber+'-1.0.0/FootballIdle-1.0.0.exe')
Add-Type -Path (Join-Path $taskRoot 'Tools/RealSleepNative.cs')
Add-Type @'
using System;using System.Runtime.InteropServices;
public static class SleepPlayerWindow {
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
}
'@
$taskPhases=@();$taskHostTimer=[Diagnostics.Stopwatch]::StartNew()
try{
    foreach($taskMode in @('paused','running')){
        $taskTag='Sleep-'+$taskStamp+'-'+$taskMode
        $taskDirectory=Join-Path $taskEvidence $taskMode;$taskScreens=Join-Path $taskDirectory 'screens'
        New-Item -ItemType Directory -Path $taskScreens|Out-Null
        $taskProfile=Join-Path $env:USERPROFILE ('AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification/'+$taskTag)
        if(Test-Path -LiteralPath $taskProfile){throw 'Existing profile must be preserved'}
        $taskLog=Join-Path $taskDirectory 'player.log'
        $taskFlags=@('-qaStart','-qaM6','-qaProfile',$taskTag,'-qaEvidenceDirectory',$taskScreens,'-logFile',$taskLog)
        $taskFlags+=if($taskMode -eq 'paused'){'-qaM6HoldPaused'}else{'-qaM6SleepProbe'}
        $taskPlayer=Start-Process -FilePath $taskExe -ArgumentList $taskFlags -WindowStyle Minimized -PassThru
        $taskWindowTimer=[Diagnostics.Stopwatch]::StartNew();$taskIconic=$false
        while($taskWindowTimer.Elapsed.TotalSeconds -lt 5 -and -not $taskPlayer.HasExited){
            $taskPlayer.Refresh();if($taskPlayer.MainWindowHandle -ne [IntPtr]::Zero){[void][SleepPlayerWindow]::ShowWindow($taskPlayer.MainWindowHandle,6);$taskIconic=[SleepPlayerWindow]::IsIconic($taskPlayer.MainWindowHandle);break};Start-Sleep -Milliseconds 50
        }
        $taskPhases+=@{mode=$taskMode;tag=$taskTag;directory=$taskDirectory;screens=$taskScreens;profile=$taskProfile;log=$taskLog;process=$taskPlayer}
        if(-not $taskIconic){throw 'Owned sleep Player was not minimized'}
        Write-Output ('REAL_SLEEP_PLAYER_STARTED mode='+$taskMode+' pid='+$taskPlayer.Id)
    }
    $taskReadies=@{}
    while($true){
        $taskReady=$true
        foreach($taskPhase in $taskPhases){
            if($taskPhase.process.HasExited){throw 'Probe exited before sleep'}
            if((Get-Content -LiteralPath $taskPhase.log -Raw -ErrorAction SilentlyContinue) -match 'QA_FAILURE|Exception:'){throw 'Probe failed before sleep'}
            $taskPhase.process.Refresh()
            if(-not [SleepPlayerWindow]::IsIconic($taskPhase.process.MainWindowHandle)){[void][SleepPlayerWindow]::ShowWindow($taskPhase.process.MainWindowHandle,6)}
            try{$taskData=Get-Content (Join-Path $taskPhase.screens 'sleep-protocol-ready.json') -Raw -ErrorAction Stop|ConvertFrom-Json -DateKind String -ErrorAction Stop;$taskReadies[$taskPhase.mode]=$taskData}catch{$taskReady=$false}
        }
        if($taskReady){break}
        if($taskHostTimer.Elapsed.TotalSeconds -gt 80){throw 'Sleep preparation timed out'}
        Start-Sleep -Milliseconds 200
    }
    $taskActive=$taskPhases|Where-Object mode -eq 'running'
    $taskPaused=$taskPhases|Where-Object mode -eq 'paused'
    $taskReadyState=$taskReadies['running'];$taskPauseState=$taskReadies['paused']
    if($taskReadyState.paused -or -not $taskPauseState.paused){throw 'Pause protocol mismatch'}
    foreach($taskData in @($taskReadyState,$taskPauseState)){
        if($taskData.state.coins -ne $taskData.state.lifetimeTD*10 -or $taskData.state.lifetimeOfflineIncome -ne 0 -or ($taskData.state.paidHires|Measure-Object -Sum).Sum -ne 0 -or ($taskData.state.levels|Measure-Object -Sum).Sum -ne 0){throw 'Unexpected pre-sleep economy/input'}
    }
    $taskTarget=[DateTime]::Parse($taskReadyState.expectedSuspendUtc,[Globalization.CultureInfo]::InvariantCulture,[Globalization.DateTimeStyles]::RoundtripKind).ToUniversalTime()
    foreach($taskPhase in $taskPhases){foreach($taskName in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $taskPhase.profile $taskName) -Destination (Join-Path $taskPhase.directory ('before-sleep-'+$taskName))}}
    while(($taskTarget-[DateTime]::UtcNow).TotalSeconds -gt .01){
        $taskRemaining=($taskTarget-[DateTime]::UtcNow).TotalMilliseconds
        Start-Sleep -Milliseconds ([Math]::Max(1,[Math]::Min(100,[int]($taskRemaining/2))))
    }
    if(([DateTime]::UtcNow-$taskTarget).TotalSeconds -gt .2){throw '29-second sleep deadline missed'}
    $taskIds=@($taskPhases|ForEach-Object {$_.process.Id})
    foreach($taskOther in [Diagnostics.Process]::GetProcessesByName('FootballIdle-1.0.0')){if($taskOther.Id -notin $taskIds){throw 'Another Player started; sleep canceled'}}
    [ordered]@{build=$BuildNumber;targetUtc=$taskTarget.ToString('o');savedUtc=$taskReadyState.savedUtc;requestedUtc=[DateTime]::UtcNow.ToString('o');seconds=600;pids=$taskIds}|ConvertTo-Json|Set-Content (Join-Path $taskEvidence 'sleep-request.json')
    Write-Output ('REAL_OS_SLEEP_REQUEST target=600s evidence='+$taskEvidence)
    $taskObservation=[RealSleepNative]::SuspendWithWakeTimer(600,$taskTarget)
    $taskObservation|ConvertTo-Json -Depth 4|Set-Content (Join-Path $taskEvidence 'native-sleep-observation.json')
    if(-not $taskObservation.returnedSuccess -or $taskObservation.elapsedSeconds -lt 590){throw 'OS sleep did not complete; observation retained'}
    foreach($taskPhase in $taskPhases){
        if(-not $taskPhase.process.WaitForExit(90000)){throw 'Post-sleep probe did not exit normally'}
        $taskPhase.process.WaitForExit();$taskExit=$taskPhase.process.ExitCode
        foreach($taskName in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $taskPhase.profile $taskName) -Destination (Join-Path $taskPhase.directory $taskName)}
        [ordered]@{build=$BuildNumber;mode=$taskPhase.mode;profileTag=$taskPhase.tag;profile=$taskPhase.profile;pid=$taskPhase.process.Id;exitCode=$taskExit;initiallyMinimized=$true;finishedUtc=[DateTime]::UtcNow.ToString('o');saveSha256=(Get-FileHash (Join-Path $taskPhase.directory 'save.json')).Hash;input='ordinary UI/new/pause/close/resume/exit; actual S3 request; no simulated clock'}|ConvertTo-Json|Set-Content (Join-Path $taskPhase.directory 'run.json')
        if($taskExit -ne 0 -or (Get-Content $taskPhase.log -Raw) -match 'QA_FAILURE|Exception:'){throw 'Post-sleep probe failed'}
    }
    try{
        $taskEvents=Get-WinEvent -FilterHashtable @{LogName='System';Id=@(1,42,107);StartTime=$taskTarget.AddMinutes(-1).ToLocalTime()}|Where-Object ProviderName -in @('Microsoft-Windows-Kernel-Power','Microsoft-Windows-Power-Troubleshooter')|ForEach-Object {[pscustomobject]@{provider=$_.ProviderName;id=$_.Id;timeUtc=$_.TimeCreated.ToUniversalTime().ToString('o');xml=$_.ToXml()}}
        $taskEvents|ConvertTo-Json -Depth 5|Set-Content (Join-Path $taskEvidence 'power-events.json')
    }catch{$_|Out-String|Set-Content (Join-Path $taskEvidence 'power-events-unavailable.txt')}
    [ordered]@{build=$BuildNumber;hostElapsedSeconds=$taskHostTimer.Elapsed.TotalSeconds;finishedUtc=[DateTime]::UtcNow.ToString('o');status='observed; independent acceptance verification required'}|ConvertTo-Json|Set-Content (Join-Path $taskEvidence 'run.json')
    Write-Output ('REAL_SLEEP_OBSERVATION_COMPLETE '+$taskEvidence)
}catch{
    $_|Out-String|Set-Content (Join-Path $taskEvidence 'failure.txt')
    foreach($taskPhase in $taskPhases){
        $taskOwned=Get-Process -Id $taskPhase.process.Id -ErrorAction SilentlyContinue
        if($taskOwned -and $taskOwned.Path -eq $taskExe){
            [void]$taskOwned.CloseMainWindow()
            if(-not $taskOwned.WaitForExit(10000)){Stop-Process -Id $taskOwned.Id}
        }
    }
    throw
}
