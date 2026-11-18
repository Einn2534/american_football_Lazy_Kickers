param([Parameter(Mandatory)][ValidateSet('M7.20','M8.2','M8.3','M8.4')][string]$BuildNumber,
      [Parameter(Mandatory)][ValidatePattern('^M7Menu-[0-9]{14}$')][string]$FixtureTag,
      [switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user'}
$root=Split-Path -Parent $PSScriptRoot
$profileRoot=Join-Path $env:USERPROFILE 'AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification'
$fixturePath=Join-Path $profileRoot ($FixtureTag+'/save.json')
$fixture=Get-Content -LiteralPath $fixturePath -Raw -Encoding utf8|ConvertFrom-Json
if($fixture.saveRevision -ne 1 -or $fixture.payload.currentLeague -ne 8 -or $fixture.payload.lastSessionState -ne 'paused' -or ($fixture.payload.paidHires -join ',') -ne '79,40,20,60'){
    throw 'Expected a fresh paused maximum-roster fixture'
}
$tag='UiDraw-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')
$profile=Join-Path $profileRoot $tag
$directory=Join-Path $root ('Evidence/'+$BuildNumber+'-'+$tag)
if((Test-Path -LiteralPath $directory) -or (Test-Path -LiteralPath $profile)){throw 'Existing evidence/profile must be preserved'}
$screens=New-Item -ItemType Directory -Path (Join-Path $directory 'screens')
New-Item -ItemType Directory -Path $profile|Out-Null
Copy-Item -LiteralPath $fixturePath -Destination (Join-Path $profile 'save.json')
Copy-Item -LiteralPath $fixturePath -Destination (Join-Path $directory 'initial-save.json')
$exe=Join-Path $root ('Builds/'+$BuildNumber+'-1.0.0/FootballIdle-1.0.0.exe')
$log=Join-Path $directory 'player.log'
$argsForPlayer=@('-screen-width','1920','-screen-height','1080','-screen-fullscreen','0','-qaContinue','-qaPerformance','-qaProfile',$tag,'-qaEvidenceDirectory',$screens.FullName,'-logFile',$log)
$process=$null
$ownedHandle=$null
try {
    $process=Start-Process -FilePath $exe -ArgumentList $argsForPlayer -WindowStyle Normal -PassThru
    $ownedHandle=$process.SafeHandle
    Write-Output ('UI_DRAW_STARTED pid='+$process.Id+' evidence='+$directory)
    $timer=[Diagnostics.Stopwatch]::StartNew()
    $normalClose=$false
    while(-not $process.WaitForExit(1000)){
        if($timer.Elapsed.TotalSeconds -gt 960){throw 'Comparative drawing run timed out'}
        if(-not (Test-Path -LiteralPath (Join-Path $screens 'ten-minutes.png'))){continue}
        $record=Get-Content -LiteralPath (Join-Path $screens 'ten-minute-result.json') -Raw -Encoding utf8|ConvertFrom-Json
        if($record.failures -ne 0 -or $record.seconds -lt 600 -or $record.onlineSeconds -lt 600 -or $record.samples -le 0 -or $record.foregroundSamples -ne $record.samples){throw 'Native foreground frame sample is incomplete or failed'}
        Start-Sleep -Seconds 1
        $process.Refresh()
        $normalClose=$process.CloseMainWindow()
        if(-not $normalClose -or -not $process.WaitForExit(12000)){throw 'Owned Player did not complete its normal close request'}
        break
    }
    if(-not $normalClose -or $process.ExitCode -ne 0){throw 'Required native sample/normal exit missing'}
    $content=Get-Content -LiteralPath $log -Raw -Encoding utf8
    if($content -match 'QA_FAILURE|Exception:'){throw 'Player logged a failure'}
    $reported=[regex]::Match($content,'(?m)^PROFILE_PATH (.+)$').Groups[1].Value.Trim()
    if([IO.Path]::GetFullPath($reported) -ne [IO.Path]::GetFullPath($profile)){throw 'Unexpected profile path'}
    foreach($name in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $profile $name) -Destination (Join-Path $directory $name)}
    $record=[ordered]@{build=$BuildNumber;exeSha256=(Get-FileHash -LiteralPath $exe).Hash;profileTag=$tag;fixtureTag=$FixtureTag;fixtureSha256=(Get-FileHash -LiteralPath (Join-Path $directory 'initial-save.json')).Hash;exitCode=$process.ExitCode;scope='Same isolated max-roster L8 fixture, real 60 s warmup and 600 s foreground sample; normal host close after the sample; one-hour acceptance not measured'}
    $record|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $directory 'run.json') -Encoding utf8
    Write-Output ('UI_DRAW_EXIT evidence='+$directory)
} finally {
    if($null -ne $process){
        try {if(-not $process.HasExited){$process.Kill();if(-not $process.WaitForExit(5000)){throw 'Owned Player did not exit after cleanup'}}}
        finally {$process.Dispose()}
    }
    [GC]::KeepAlive($ownedHandle)
}
