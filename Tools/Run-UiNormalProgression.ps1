param([switch]$UserTimeAgreed,[ValidateRange(1,75)][int]$Minutes=40,
      [ValidateSet('M8.2','M8.3','M8.4')][string]$BuildNumber='M8.4',
      [ValidateSet('balanced','pass')][string]$Policy='pass')
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user'}
$root=Split-Path -Parent $PSScriptRoot
$build=$BuildNumber
$tag='UiNormal-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$directory=Join-Path $root ('Evidence/'+$build+'-'+$tag)
$profile=Join-Path $env:USERPROFILE ('AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification/'+$tag)
if((Test-Path -LiteralPath $directory) -or (Test-Path -LiteralPath $profile)){throw 'Existing evidence/profile must be preserved'}
$exe=Join-Path $root ('Builds/'+$build+'-1.0.0/FootballIdle-1.0.0.exe')
$screens=New-Item -ItemType Directory -Path (Join-Path $directory 'screens')
$log=Join-Path $directory 'player.log'
Copy-Item -LiteralPath (Join-Path $root 'Assets/Resources/Data/game-config.json') -Destination (Join-Path $directory 'production-master.json')
$argsForPlayer=@('-screen-width','1920','-screen-height','1080','-screen-fullscreen','0','-qaStart','-qaPolicy',$Policy,'-qaProfile',$tag,'-qaEvidenceDirectory',$screens.FullName,'-logFile',$log)
$process=$null
$ownedHandle=$null
try {
    $process=Start-Process -FilePath $exe -ArgumentList $argsForPlayer -WindowStyle Normal -PassThru
    $ownedHandle=$process.SafeHandle
    Write-Output ('UI_NORMAL_STARTED pid='+$process.Id+' evidence='+$directory)
    $timer=[Diagnostics.Stopwatch]::StartNew()
    $observed=$null
    $previousRevision=-1
    $previousLeague=-1
    while(-not $process.WaitForExit(1500)){
        if($timer.Elapsed.TotalMinutes -ge $Minutes){throw 'Normal progression time limit reached'}
        if((Test-Path -LiteralPath $log) -and (Select-String -LiteralPath $log -Pattern 'QA_FAILURE|Exception:' -Quiet)){throw 'Player logged a failure'}
        $savePath=Join-Path $profile 'save.json'
        if(-not (Test-Path -LiteralPath $savePath)){continue}
        try {$raw=[IO.File]::ReadAllBytes($savePath)} catch [IO.IOException] {continue}
        $save=[Text.Encoding]::UTF8.GetString($raw).TrimStart([char]0xFEFF)|ConvertFrom-Json
        if($save.saveRevision -eq $previousRevision){continue}
        $previousRevision=$save.saveRevision
        $s=$save.payload
        if($s.currentLeague -ne $previousLeague){Write-Output ('UI_NORMAL_LEAGUE '+$s.currentLeague+' td='+$s.lifetimeTD+' blocks='+$s.blocks+' catches='+$s.catches);$previousLeague=$s.currentLeague}
        if($s.blocks -lt 1 -or $s.passAttempts -lt 1 -or $s.catches -lt 1 -or $s.roleTD[3] -lt 1){continue}
        [IO.File]::WriteAllBytes((Join-Path $directory 'goal-observed-save.json'),$raw)
        $observed=$s
        $process.Refresh()
        if(-not $process.CloseMainWindow() -or -not $process.WaitForExit(12000)){throw 'Owned Player did not complete its normal close request'}
        break
    }
    if($null -eq $observed -or $process.ExitCode -ne 0){throw 'Required progression/normal exit missing'}
    $content=Get-Content -LiteralPath $log -Raw -Encoding utf8
    if($content -match 'QA_FAILURE|Exception:|QA_POLICY_UNSCRIPTED_INPUT'){throw 'Player logged a failure'}
    $reported=[regex]::Match($content,'(?m)^PROFILE_PATH (.+)$').Groups[1].Value.Trim()
    if([IO.Path]::GetFullPath($reported) -ne [IO.Path]::GetFullPath($profile)){throw 'Unexpected profile path'}
    foreach($name in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $profile $name) -Destination (Join-Path $directory $name)}
    $final=(Get-Content -LiteralPath (Join-Path $directory 'save.json') -Raw -Encoding utf8|ConvertFrom-Json).payload
    if($final.lastSessionState -ne 'exited' -or $final.blocks -lt $observed.blocks -or $final.catches -lt $observed.catches -or $final.offline.claimSequence -ne 0){throw 'Normal exit did not preserve observed progression'}
    $record=[ordered]@{build=$build;policy=$Policy;exeSha256=(Get-FileHash -LiteralPath $exe).Hash;profileTag=$tag;profile=$profile;elapsedSeconds=$timer.Elapsed.TotalSeconds;exitCode=$process.ExitCode;input='Normal gameplay clock and master, automated ordinary Button actions; native close request after first successful receiver TD and defense block';saveSha256=(Get-FileHash -LiteralPath (Join-Path $directory 'save.json')).Hash}
    $record|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $directory 'run.json') -Encoding utf8
    Write-Output ('UI_NORMAL_EXIT evidence='+$directory)
} finally {
    if($null -ne $process){
        try {if(-not $process.HasExited){$process.Kill();if(-not $process.WaitForExit(5000)){throw 'Owned Player did not exit after cleanup'}}}
        finally {$process.Dispose()}
    }
    [GC]::KeepAlive($ownedHandle)
}
