param([string]$BuildNumber='')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path -Parent $PSScriptRoot
if(-not $BuildNumber){$BuildNumber=(Get-Content (Join-Path $taskRoot 'Assets/Resources/Data/game-config.json') -Raw|ConvertFrom-Json).buildNumber}
if($BuildNumber -notmatch '^M[78]\.\d+$'){throw 'Invalid candidate identifier'}
$taskLabel=$BuildNumber+'-ReleaseCandidate'
$taskInfo=Get-Content (Join-Path $taskRoot ('Builds/'+$taskLabel+'-1.0.0/build-info.txt')) -Raw
if($taskInfo -notmatch 'QA harness False'){throw 'Only a non-QA candidate may pass distribution inspection'}
$taskCode=(Get-Content (Join-Path $taskRoot 'Tools/inspect-candidate.cs') -Raw).Replace('__BUILD_LABEL__',$taskLabel)
$taskEvalFile=Join-Path $taskRoot ('Temp/'+$taskLabel+'-inspection.cs')
[IO.File]::WriteAllText($taskEvalFile,$taskCode,[Text.UTF8Encoding]::new($false))
unity command 'script eval' --file $taskEvalFile --project-path $taskRoot --format json | Set-Content (Join-Path $taskRoot ('Evidence/'+$taskLabel+'-code-inspection-command.json'))
if($LASTEXITCODE -ne 0){throw 'Candidate metadata inspection failed'}
$taskCommand=Get-Content (Join-Path $taskRoot ('Evidence/'+$taskLabel+'-code-inspection-command.json')) -Raw|ConvertFrom-Json
if(-not $taskCommand.success){throw 'Editor did not confirm candidate inspection'}
$taskReport=Get-Content (Join-Path $taskRoot ('Evidence/'+$taskLabel+'-code-inspection.json')) -Raw|ConvertFrom-Json
if($taskReport.result -ne 'PASS' -or -not $taskReport.qaTypesAbsent -or -not $taskReport.editorTestDependenciesAbsent){throw 'Candidate metadata was not accepted'}
Write-Output ('STATIC_CANDIDATE_INSPECTION_PASS '+$taskLabel+'; Player not started')
