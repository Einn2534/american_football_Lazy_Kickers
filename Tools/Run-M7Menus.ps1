param([string]$BuildNumber='M7.5',[string]$ProfileTag=('M7Menu-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')),[ValidateSet('Normal','Minimized')][string]$WindowStyle='Minimized',[switch]$MaximumUi,[switch]$Polish,[switch]$UserTimeAgreed)
$ErrorActionPreference='Stop'
if(-not $UserTimeAgreed){throw 'Player launch is disabled until a time has been agreed with the user who is using this PC'}
if($BuildNumber -notmatch '^M[78]\.\d+$' -or $ProfileTag -notmatch '^M7Menu-[0-9]{14}$'){throw 'Invalid UI scenario identifier'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$exe=Join-Path $taskRoot ('Builds/'+$BuildNumber+'-1.0.0/FootballIdle-1.0.0.exe')
$evidence=Join-Path $taskRoot ('Evidence/'+$BuildNumber+'-'+$ProfileTag)
if(Test-Path -LiteralPath $evidence){throw 'Existing evidence must be preserved'}
$screens=Join-Path $evidence 'screens';New-Item -ItemType Directory -Path $screens | Out-Null
$log=Join-Path $evidence 'player.log'
$taskMode=if($MaximumUi -or $Polish){'-qaContinue'}else{'-qaStart'}
$taskArgs=@('-screen-width','1920','-screen-height','1080','-screen-fullscreen','0',$taskMode,'-qaM7','-qaProfile',$ProfileTag,'-qaEvidenceDirectory',$screens,'-logFile',$log)
if($MaximumUi){$taskArgs+='-qaM7MaxUi'}
if($Polish){$taskArgs+='-qaM7Polish'}
$p=$null
$taskOwnedHandle=$null
try {
$p=Start-Process -FilePath $exe -ArgumentList $taskArgs -WindowStyle $WindowStyle -PassThru
$taskOwnedHandle=$p.SafeHandle
$record=[ordered]@{build=$BuildNumber;profileTag=$ProfileTag;pid=$p.Id;windowStyle=$WindowStyle;maximumUiFixture=[bool]$MaximumUi;startedUtc=[DateTime]::UtcNow.ToString('o');input='normal UI events and same navigation method as Tab; not physical input'}
$record|ConvertTo-Json|Set-Content (Join-Path $evidence 'run-start.json') -Encoding utf8
Write-Output ('MENU_PLAYER_STARTED pid='+$p.Id+' evidence='+$evidence)
if(-not $p.WaitForExit(180000)){throw 'Owned menu Player timed out; evidence retained'}
$p.WaitForExit();$record.exitCode=$p.ExitCode;$record.finishedUtc=[DateTime]::UtcNow.ToString('o')
$content=Get-Content -LiteralPath $log -Raw
$match=[regex]::Match($content,'(?m)^PROFILE_PATH (.+)$')
if($match.Success){
    $saveDirectory=[IO.Path]::GetFullPath($match.Groups[1].Value.Trim())
    $allowed=[IO.Path]::GetFullPath((Join-Path $env:USERPROFILE 'AppData/LocalLow/LazyKickersProject/アメフト放置ゲーム/Verification'))+[IO.Path]::DirectorySeparatorChar
    if(-not $saveDirectory.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase) -or (Split-Path -Leaf $saveDirectory) -ne $ProfileTag){throw 'Unexpected profile directory'}
    foreach($file in @('save.json','save.bak')){if(Test-Path -LiteralPath (Join-Path $saveDirectory $file)){Copy-Item -LiteralPath (Join-Path $saveDirectory $file) -Destination (Join-Path $evidence $file)}}
    $record.profile=$saveDirectory;$record.saveSha256=(Get-FileHash -LiteralPath (Join-Path $evidence 'save.json') -Algorithm SHA256).Hash
}
$record|ConvertTo-Json|Set-Content (Join-Path $evidence 'run.json') -Encoding utf8
if($record.exitCode -ne 0 -or $content -notmatch 'QA_MENU_SWEEP_COMPLETE failures=0 unscriptedInputs=0' -or $content -match 'QA_FAILURE|Exception:|QA_MENU_UNSCRIPTED_INPUT'){throw 'Menu scenario did not pass; all evidence retained'}
Write-Output ('MENU_SCENARIO_PASS evidence='+$evidence)
} finally {
    if($null -ne $p){
        try {
            if(-not $p.HasExited){
                $p.Kill()
                if(-not $p.WaitForExit(5000)){throw 'Owned menu Player did not exit after cleanup; evidence retained'}
            }
        } finally {$p.Dispose()}
    }
    [GC]::KeepAlive($taskOwnedHandle)
}
