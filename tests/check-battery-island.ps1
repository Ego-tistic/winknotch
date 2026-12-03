$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -AssemblyName System.Windows.Forms
function Press($button){$button.SetFocus(); $focused=[Windows.Automation.AutomationElement]::FocusedElement; if($focused.Current.ProcessId -ne $button.Current.ProcessId){throw 'Focus did not reach WinKnotch'}; [Windows.Forms.SendKeys]::SendWait('{ENTER}')}
$root=[Windows.Automation.AutomationElement]::RootElement
$w=$root.FindFirst([Windows.Automation.TreeScope]::Children,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'WinKnotch'))
function Find($name){$w.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name))}
$buttons=$w.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'Battery details'))
$b=$buttons | Where-Object {-not $_.Current.IsOffscreen} | Select-Object -First 1
if(-not $b){$b=$buttons | Select-Object -First 1}
if(-not $b){throw 'Battery action missing'}
Press $b
Start-Sleep -Milliseconds 2200
foreach($name in @('Close Battery','Health','Time remaining','Time to full','Temperature')){if(-not (Find $name)){throw "Missing battery detail $name"}}
'Battery details bubble opens and contains all requested readings'
$texts=$w.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition) | Where-Object {$_.Current.Name -match 'PREVIEW|of design|3h|Unavailable'}
$texts | ForEach-Object {$_.Current.Name}
$close=Find 'Close Battery'
Press $close
Start-Sleep -Milliseconds 2000
Press $b
Start-Sleep -Milliseconds 2000
$close=Find 'Close Battery';if(-not $close){throw 'Battery bubble did not reopen'}
Press $close
'Battery bubble closes and reopens'
Get-Process WinKnotch -ErrorAction Stop | Select-Object Id,Responding
