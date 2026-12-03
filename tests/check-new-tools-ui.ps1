$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$root=[Windows.Automation.AutomationElement]::RootElement
function Window($name){$root.FindFirst([Windows.Automation.TreeScope]::Children,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name))}
$window=Window 'WinKnotch'
if(-not $window){throw 'WinKnotch window missing'}
function Button($name){$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.AndCondition]::new([Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name),[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::Button)))}
function Click($name){$b=Button $name;if(-not $b){throw "Missing button $name"};([Windows.Automation.InvokePattern]$b.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke();Start-Sleep -Milliseconds 650; "Invoked $name"}
Click 'Tabs'
Click 'Clipboard'
Click 'Open notes bubble'
$notes=Button 'Close Notes';if(-not $notes){throw 'Notes bubble missing'}
'Notes bubble opens'
([Windows.Automation.InvokePattern]$notes.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
Start-Sleep -Milliseconds 200
Click 'Open notes bubble'
$notes=Button 'Close Notes';if(-not $notes){throw 'Notes bubble did not reopen'}
([Windows.Automation.InvokePattern]$notes.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
'Notes bubble reopens'
Click 'Shelf'
Click 'Files'
Click 'Clock'
Click 'Expand clock tools'
Click 'Focus mode'
Click 'Focus for 15 minutes'
Click 'Start or pause focus'
Start-Sleep -Seconds 1
Click 'Start or pause focus'
Click 'Reset focus'
Click 'Media'
Click 'Choose audio output'
if(-not (Button 'Mute microphone')){throw 'Microphone button missing'}
'Microphone controls present; device state was not changed'
Click 'Open now-playing queue'
Start-Sleep -Seconds 1
$queue=Button 'Close Now playing · Queue';if(-not $queue){throw 'Queue bubble missing'}
([Windows.Automation.InvokePattern]$queue.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
'Queue bubble opens'
Click 'Choose audio output'
Get-Process WinKnotch -ErrorAction Stop | Select-Object Id,Responding
