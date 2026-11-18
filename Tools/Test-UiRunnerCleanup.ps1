param([string]$Tag=('M8.2-runner-cleanup-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')))
$ErrorActionPreference='Stop'
if($Tag -notmatch '^M8\.2-runner-cleanup-[0-9]{14}$'){throw 'Invalid evidence tag'}
$taskRoot=Split-Path -Parent $PSScriptRoot
$taskEvidence=Join-Path $taskRoot ('Evidence/UIRefresh/'+$Tag)
if(Test-Path -LiteralPath $taskEvidence){throw 'Existing evidence must be preserved'}
New-Item -ItemType Directory -Path $taskEvidence|Out-Null
$taskProbeCode=[Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes('[Threading.Thread]::Sleep(45000)'))
$taskExecutable=(Get-Process -Id $PID).Path
$taskRows=@()
foreach($taskRunner in @('Run-M7Menus.ps1','Run-M7Reopen.ps1')){
    $taskScript=Join-Path $PSScriptRoot $taskRunner
    $taskTokens=$null;$taskErrors=$null
    $taskAst=[Management.Automation.Language.Parser]::ParseFile($taskScript,[ref]$taskTokens,[ref]$taskErrors)
    if($taskErrors){throw $taskErrors}
    $taskTry=@($taskAst.FindAll({param($node) $node -is [Management.Automation.Language.TryStatementAst] -and $null -ne $node.Finally -and $node.Body.Extent.Text.Contains('Start-Process')},$true))
    if($taskTry.Count -ne 1){throw 'Expected the single process-owning try/finally'}
    $taskFinally=$taskTry[0].Finally.Extent.Text
    foreach($taskScenario in @('exception-while-running','already-exited','before-start-failure')){
        $taskOwnedPlayer=$null;$taskObserver=$null;$taskBystander=$null;$taskOwnedHandle=$null
        try {
            # These are silent, hidden PowerShell probes, never the game or a visible window.
            $taskBystander=Start-Process -FilePath $taskExecutable -ArgumentList @('-NoProfile','-NonInteractive','-EncodedCommand',$taskProbeCode) -WindowStyle Hidden -PassThru
            $taskBystanderHandle=$taskBystander.SafeHandle
            if($taskScenario -ne 'before-start-failure'){
                $taskOwnedPlayer=Start-Process -FilePath $taskExecutable -ArgumentList @('-NoProfile','-NonInteractive','-EncodedCommand',$taskProbeCode) -WindowStyle Hidden -PassThru
                $taskOwnedHandle=$taskOwnedPlayer.SafeHandle
                # Cache the observer handle now, while the child is known alive.
                $taskObserver=[Diagnostics.Process]::GetProcessById($taskOwnedPlayer.Id)
                $taskObserverHandle=$taskObserver.SafeHandle
                if($taskScenario -eq 'already-exited'){$taskOwnedPlayer.Kill();$taskOwnedPlayer.WaitForExit()}
            }
            if($taskRunner -eq 'Run-M7Menus.ps1'){$p=$taskOwnedPlayer}else{$taskPlayer=$taskOwnedPlayer}
            $taskBody=if($taskScenario -eq 'already-exited'){'try { } finally '}else{'try { throw "Injected cleanup boundary" } finally '}
            $taskExercise=[ScriptBlock]::Create($taskBody+$taskFinally)
            try {
                & $taskExercise
                if($taskScenario -ne 'already-exited'){throw 'Expected injected exception'}
            } catch {
                if($taskScenario -eq 'already-exited' -or $_.Exception.Message -ne 'Injected cleanup boundary'){throw}
            }
            $taskOwnedExited=$null -eq $taskObserver -or $taskObserver.WaitForExit(5000)
            $taskBystanderAlive=-not $taskBystander.HasExited
            if(-not $taskOwnedExited -or -not $taskBystanderAlive){throw 'Cleanup affected the wrong process or left its child alive'}
            $taskRows+=@{runner=$taskRunner;scenario=$taskScenario;ownedExited=$taskOwnedExited;bystanderStillRunning=$taskBystanderAlive;runnerSha256=(Get-FileHash -LiteralPath $taskScript -Algorithm SHA256).Hash;result='PASS'}
        } finally {
            if($null -ne $taskObserver){if(-not $taskObserver.HasExited){$taskObserver.Kill();$taskObserver.WaitForExit()};$taskObserver.Dispose()}
            if($null -ne $taskBystander){if(-not $taskBystander.HasExited){$taskBystander.Kill();$taskBystander.WaitForExit()};$taskBystander.Dispose()}
            if($null -ne $taskOwnedPlayer){$taskOwnedPlayer.Dispose()}
            [GC]::KeepAlive($taskOwnedHandle);[GC]::KeepAlive($taskBystanderHandle);[GC]::KeepAlive($taskObserverHandle)
        }
    }
    try {
        if($taskRunner -eq 'Run-M7Reopen.ps1'){& $taskScript -Menus '__guard_must_not_be_read__'}else{& $taskScript -BuildNumber M8.2}
        throw 'Time-agreement guard did not reject the invocation'
    } catch {if($_.Exception.Message -notlike '*time has been agreed*'){throw}}
}
$taskReport=@{result='PASS';tests=$taskRows;timeAgreementGuards='REJECTED before launch';recordedUtc=[DateTime]::UtcNow.ToString('o');scope='Actual finally AST with hidden, silent PowerShell children; exception, already-exited, and before-start paths';limits='No game Player started. Does not prove actual Player launch, UI, saving, or performance.'}
$taskReport|ConvertTo-Json -Depth 6|Set-Content -LiteralPath (Join-Path $taskEvidence 'verification.json') -Encoding utf8
Write-Output ('UI_RUNNER_CLEANUP_PASS '+$taskEvidence)
