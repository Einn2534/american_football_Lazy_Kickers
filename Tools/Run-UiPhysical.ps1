param([Parameter(Mandatory)][ValidateSet('M7.20','M8.4')][string]$BuildNumber,
      [Parameter(Mandatory)][ValidateSet('Guidance','Purchase','Max')][string]$Case,
      [Parameter(Mandatory)][ValidatePattern('^M7Menu-[0-9]{14}$')][string]$ProfileTag,
      [ValidateRange(2,15)][int]$Minutes=8,[switch]$Standard1080,[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user'}
$root=Split-Path -Parent $PSScriptRoot
$profile=Join-Path $env:USERPROFILE ('AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification/'+$ProfileTag)
$source=Join-Path $profile 'save.json'
$initial=(Get-Content -LiteralPath $source -Raw -Encoding utf8|ConvertFrom-Json).payload
$display=if($Standard1080){@(1920,1080,100)}else{@(1280,720,150)}
if($initial.settings.width -ne $display[0] -or $initial.settings.height -ne $display[1] -or $initial.settings.uiScale -ne $display[2] -or $initial.lastSessionState -ne 'paused'){
    throw 'Expected a prepared, paused profile at the requested display size'
}
$directory=Join-Path $root ('Evidence/'+$BuildNumber+'-Physical-'+$Case+'-'+$ProfileTag)
if(Test-Path -LiteralPath $directory){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $directory|Out-Null
Copy-Item -LiteralPath $source -Destination (Join-Path $directory 'initial-save.json')
$exe=Join-Path $root ('Builds/'+$BuildNumber+'-1.0.0/FootballIdle-1.0.0.exe')
$log=Join-Path $directory 'player.log'
$process=$null
$ownedHandle=$null
try {
    $process=Start-Process -FilePath $exe -ArgumentList @('-qaProfile',$ProfileTag,'-logFile',$log) -WindowStyle Normal -PassThru
    $ownedHandle=$process.SafeHandle
    Write-Output ('UI_PHYSICAL_STARTED pid='+$process.Id+' evidence='+$directory)
    $normalExit=$process.WaitForExit($Minutes*60000)
    if(-not $normalExit){
        $process.Refresh()
        if(-not $process.CloseMainWindow() -or -not $process.WaitForExit(12000)){throw 'Native physical session exceeded its time bound'}
    }
    $content=Get-Content -LiteralPath $log -Raw -Encoding utf8
    $reported=[regex]::Match($content,'(?m)^PROFILE_PATH (.+)$').Groups[1].Value.Trim()
    if([IO.Path]::GetFullPath($reported) -ne [IO.Path]::GetFullPath($profile)){throw 'Unexpected profile path'}
    foreach($name in @('save.json','save.bak')){Copy-Item -LiteralPath (Join-Path $profile $name) -Destination (Join-Path $directory $name)}
    $record=[ordered]@{build=$BuildNumber;case=$Case;profileTag=$ProfileTag;exeSha256=(Get-FileHash -LiteralPath $exe).Hash;exitCode=$process.ExitCode;timeBoundReached=-not $normalExit;input='Native game window; only the isolated profile flag; actions performed and screen captured with Windows input'}
    $record|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $directory 'run.json') -Encoding utf8
    if(-not $normalExit -or $process.ExitCode -ne 0 -or $content -match 'QA_FAILURE|Exception:'){throw 'Physical confirmation did not end normally; evidence retained'}
    Write-Output ('UI_PHYSICAL_EXIT evidence='+$directory)
} finally {
    if($null -ne $process){
        try {if(-not $process.HasExited){$process.Kill();if(-not $process.WaitForExit(5000)){throw 'Owned Player did not exit after cleanup'}}}
        finally {$process.Dispose()}
    }
    [GC]::KeepAlive($ownedHandle)
}
