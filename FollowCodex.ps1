param([switch]$Disable)
$ErrorActionPreference='Stop'
$dir=Join-Path $env:LOCALAPPDATA 'Programs\CodexSwitch'
$exe=Join-Path $dir 'CodexSwitch.exe'
if(-not(Test-Path -LiteralPath $exe -PathType Leaf)){throw 'Install CodexSwitch before registering.'}
$principal=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$name='CodexSwitch - Follow Codex ('+$env:USERNAME+')'
$log='Microsoft-Windows-AppModel-Runtime/Admin'
$query="*[System[(EventID=201)] and EventData[Data[@Name='ApplicationName']='OpenAI.Codex_2p2nqsd0c76g0!App']]"
$service=New-Object -ComObject Schedule.Service
$service.Connect()
$root=$service.GetFolder('\')
$existing=$root.GetTasks(1)|Where-Object Name -eq $name
if($existing){
  if($existing.Definition.Actions.Item(1).Path -ne $exe -or $existing.Definition.Actions.Item(1).Arguments -ne '--follow'){throw 'Existing unrelated task. No changes made.'}
  $existing.Enabled=(!$Disable)
  return
}
if($Disable){return}
$task=$service.NewTask(0)
$task.RegistrationInfo.Description='Start the local Codex quota bar on Codex Desktop activation. Exits with Codex.'
$task.Principal.UserId=$principal
$task.Principal.LogonType=3
$task.Principal.RunLevel=0
$task.Settings.MultipleInstances=2
$task.Settings.DisallowStartIfOnBatteries=$false
$task.Settings.StopIfGoingOnBatteries=$false
$task.Settings.ExecutionTimeLimit='PT0S'
$task.Settings.AllowHardTerminate=$false
$trigger=$task.Triggers.Create(0)
$trigger.Subscription="<QueryList><Query Id='0' Path='$log'><Select Path='$log'>$query</Select></Query></QueryList>"
$action=$task.Actions.Create(0)
$action.Path=$exe
$action.Arguments='--follow'
$action.WorkingDirectory=$dir
$registered=$root.RegisterTaskDefinition($name,$task,2,$principal,$null,3)
if(!$registered.Enabled -or $registered.Definition.Actions.Item(1).Path -ne $exe){throw 'Registration could not be verified.'}
'Registered and enabled'
