param([Parameter(Mandatory)][string]$Menus,[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$taskSource=[IO.Path]::GetFullPath((Join-Path $taskRoot $Menus))
$taskAllowed=[IO.Path]::GetFullPath((Join-Path $taskRoot 'Evidence'))+[IO.Path]::DirectorySeparatorChar
if(-not $taskSource.StartsWith($taskAllowed,[StringComparison]::OrdinalIgnoreCase)){throw 'Source evidence outside workspace'}
$taskRun=Get-Content (Join-Path $taskSource 'run.json') -Raw|ConvertFrom-Json
if($taskRun.build -notmatch '^M[78]\.\d+$' -or $taskRun.profileTag -notmatch '^M7Menu-[0-9]{14}$'){throw 'Invalid source run'}
$taskProfile=[IO.Path]::GetFullPath($taskRun.profile)
$taskProfileAllowed=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification'))+[IO.Path]::DirectorySeparatorChar
if(-not $taskProfile.StartsWith($taskProfileAllowed,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $taskProfile) -ne $taskRun.profileTag){throw 'Unexpected profile'}
$taskHash=(Get-FileHash (Join-Path $taskProfile 'save.json')).Hash
if($taskHash -ne $taskRun.saveSha256){throw 'Profile has changed since source run'}
$taskExe=Join-Path $taskRoot ('Builds/'+$taskRun.build+'-1.0.0/FootballIdle-1.0.0.exe')
$taskPaths=@()
foreach($taskPhase in @('title-reopen','continue')){
    $taskEvidence=Join-Path $taskRoot ('Evidence/'+$taskRun.build+'-'+$taskPhase+'-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss'))
    if(Test-Path -LiteralPath $taskEvidence){throw 'Existing evidence must be preserved'}
    $taskScreens=Join-Path $taskEvidence 'screens';New-Item -ItemType Directory -Path $taskScreens|Out-Null
    $taskLog=Join-Path $taskEvidence 'player.log'
    $taskArgs=@('-qaProfile',$taskRun.profileTag,'-qaEvidenceDirectory',$taskScreens,'-logFile',$taskLog)
    if($taskPhase -eq 'title-reopen'){$taskArgs+='-qaInspectTitle'}else{$taskArgs+=@('-qaContinue','-qaM6');Copy-Item (Join-Path $taskProfile 'save.json') (Join-Path $taskEvidence 'before-save.json')}
    $taskPlayer=$null
    $taskOwnedHandle=$null
    try {
    $taskPlayer=Start-Process -FilePath $taskExe -ArgumentList $taskArgs -WindowStyle Normal -PassThru
    $taskOwnedHandle=$taskPlayer.SafeHandle
    if(-not $taskPlayer.WaitForExit(90000)){throw 'Owned reopen Player timed out; evidence retained'}
    $taskPlayer.WaitForExit()
    $taskLogText=Get-Content $taskLog -Raw
    if($taskPlayer.ExitCode -ne 0 -or $taskLogText -match 'QA_FAILURE|Exception:'){throw 'Native reopen validation failed'}
    $taskRecord=[ordered]@{build=$taskRun.build;sourceRun=$taskRun.profileTag;profileTag=$taskRun.profileTag;profile=$taskProfile;pid=$taskPlayer.Id;exitCode=$taskPlayer.ExitCode;finishedUtc=[DateTime]::UtcNow.ToString('o');input='normal UI events; separate native process; actual elapsed UTC; no clock fixture'}
    if($taskPhase -eq 'title-reopen'){
        $taskAfterHash=(Get-FileHash (Join-Path $taskProfile 'save.json')).Hash
        $taskRecord.beforeSha256=$taskHash;$taskRecord.afterSha256=$taskAfterHash
        $taskRecord.preferences=Get-Content (Join-Path $taskScreens 'title-preferences.json') -Raw|ConvertFrom-Json
        $taskRecord.screen=Get-Content (Join-Path $taskScreens 'title-screen.json') -Raw|ConvertFrom-Json
        $taskRecord.pass=$taskHash -eq $taskAfterHash
        $taskRecord|ConvertTo-Json -Depth 5|Set-Content (Join-Path $taskEvidence 'verification.json')
        if(-not $taskRecord.pass){throw 'Title inspection changed the financial save'}
    }else{
        foreach($taskName in @('save.json','save.bak')){Copy-Item (Join-Path $taskProfile $taskName) (Join-Path $taskEvidence $taskName)}
    }
    $taskRecord|ConvertTo-Json -Depth 5|Set-Content (Join-Path $taskEvidence 'run.json')
    $taskPaths+=$taskEvidence
    Write-Output ('REOPEN_PHASE_COMPLETE '+$taskEvidence)
    } finally {
        if($null -ne $taskPlayer){
            try {
                if(-not $taskPlayer.HasExited){
                    $taskPlayer.Kill()
                    if(-not $taskPlayer.WaitForExit(5000)){throw 'Owned reopen Player did not exit after cleanup; evidence retained'}
                }
            } finally {$taskPlayer.Dispose()}
        }
        [GC]::KeepAlive($taskOwnedHandle)
    }
}
python (Join-Path $taskRoot 'Tools/verify_m7_run.py') $taskSource $taskPaths[0] $taskPaths[1]
if($LASTEXITCODE -ne 0){throw 'Independent reopen verification failed'}
