param([string]$Tag='')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path -Parent $PSScriptRoot
if(-not $Tag){$Tag=(Get-Content (Join-Path $taskRoot 'Assets/Resources/Data/game-config.json') -Raw|ConvertFrom-Json).buildNumber+'-ReleaseCandidate-Bound'}
if($Tag -notmatch '^M[78]\.\d+(?:-[A-Za-z][A-Za-z0-9-]*)?$'){throw 'Invalid test identifier'}
$taskPrefix=Join-Path $taskRoot ('Evidence/'+$Tag)
foreach($taskSuffix in @('-test-inputs.json','-test-binding.json','-tests-start.json','-tests.json','-recompile.json','-precompile-inputs.json')){
 if(Test-Path -LiteralPath ($taskPrefix+$taskSuffix)){throw 'Existing test evidence must be preserved'}
}
py -3.11 (Join-Path $taskRoot 'Tools/bind_editor_test_inputs.py') prepare $Tag
if($LASTEXITCODE -ne 0){throw 'Precompile source capture failed'}
unity command 'script recompile' --project-path $taskRoot --format json | Set-Content ($taskPrefix+'-recompile.json')
if(-not (Get-Content ($taskPrefix+'-recompile.json') -Raw|ConvertFrom-Json).success){throw 'Fresh import/recompile request was not confirmed; inspect the existing compile before retrying'}
$taskCompileTimer=[Diagnostics.Stopwatch]::StartNew()
do {
 unity command 'script recompile_status' --project-path $taskRoot --format json | Set-Content ($taskPrefix+'-compile.json')
 $taskCompile=Get-Content ($taskPrefix+'-compile.json') -Raw|ConvertFrom-Json
 if($taskCompile.success){
  if($taskCompile.data.result.compilationFailed -or $taskCompile.data.result.failed){throw 'Compilation failed'}
  if($taskCompile.data.result.status -in @('up_to_date','completed')){break}
 }
 if($taskCompileTimer.Elapsed.TotalSeconds -gt 120){throw 'Compile observation timed out; inspect the existing compile before retrying'}
 Start-Sleep -Seconds 1
} while($true)
unity command 'script eval' --code 'UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);' --project-path $taskRoot --format json | Set-Content ($taskPrefix+'-empty-scene.json')
if(-not (Get-Content ($taskPrefix+'-empty-scene.json') -Raw|ConvertFrom-Json).success){throw 'Empty test scene was not prepared'}
py -3.11 (Join-Path $taskRoot 'Tools/bind_editor_test_inputs.py') begin $Tag
if($LASTEXITCODE -ne 0){throw 'Test input capture failed'}
unity command 'test run' --mode all --async-tests --project-path $taskRoot --format json | Set-Content ($taskPrefix+'-tests-start.json')
if(-not (Get-Content ($taskPrefix+'-tests-start.json') -Raw|ConvertFrom-Json).success){throw 'Tests did not start'}
$taskTimer=[Diagnostics.Stopwatch]::StartNew()
do {
 Start-Sleep -Seconds 1
 unity command 'test status' --project-path $taskRoot --format json | Set-Content ($taskPrefix+'-tests-live.json')
 $taskStatus=Get-Content ($taskPrefix+'-tests-live.json') -Raw|ConvertFrom-Json
 if($taskStatus.success -and $taskStatus.data.result.status -eq 'completed'){
  Copy-Item -LiteralPath ($taskPrefix+'-tests-live.json') -Destination ($taskPrefix+'-tests.json');break
 }
 if($taskTimer.Elapsed.TotalSeconds -gt 180){throw 'Test observation timed out; do not restart without inspecting the existing run'}
} while($true)
unity command 'console status' --project-path $taskRoot --format json | Set-Content ($taskPrefix+'-console.json')
py -3.11 (Join-Path $taskRoot 'Tools/bind_editor_test_inputs.py') finish $Tag --tests ($taskPrefix+'-tests.json') --console ($taskPrefix+'-console.json')
if($LASTEXITCODE -ne 0){throw 'Test source binding failed; raw evidence retained'}
unity command 'script eval' --code 'LazyKickers.Editor.JapaneseFontSetup.Generate();' --project-path $taskRoot --format json | Set-Content ($taskPrefix+'-canonical-font.json')
if(-not (Get-Content ($taskPrefix+'-canonical-font.json') -Raw|ConvertFrom-Json).success){throw 'Canonical font regeneration failed; Player visual validation remains separate'}
Write-Output ('BOUND_EDITOR_TESTS_PASS '+$Tag+'; no Player start or runtime/performance claim')
