$ErrorActionPreference='Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class LiveIslandTabMessage {
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
}
'@
$root=[Windows.Automation.AutomationElement]::RootElement
$window=$root.FindFirst([Windows.Automation.TreeScope]::Children,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'WinKnotch'))
if(-not $window){throw 'WinKnotch is not running'}
function FindControl($name,$controlType){
    $window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.AndCondition]::new(
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name),
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,$controlType)))
}
function ClickButton($name){
    if($name -in @('Media','Clock','Apps','Files','Notes')){
        $null=[LiveIslandTabMessage]::SendMessage([IntPtr]$window.Current.NativeWindowHandle,0x312,[IntPtr]0x4250,[IntPtr]::Zero)
        Start-Sleep -Milliseconds 100
    }
    $button=FindControl $name ([Windows.Automation.ControlType]::Button)
    if(-not $button){throw "Missing button: $name"}
    ([Windows.Automation.InvokePattern]$button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern)).Invoke()
    Start-Sleep -Milliseconds 800
}
$notes=FindControl 'Notes' ([Windows.Automation.ControlType]::Button)
if($notes.Current.IsOffscreen){ClickButton 'Tabs'}
ClickButton 'Notes'
$edit=FindControl 'Quick notes' ([Windows.Automation.ControlType]::Edit)
if($edit.Current.IsOffscreen){ClickButton 'Tabs';ClickButton 'Notes';$edit=FindControl 'Quick notes' ([Windows.Automation.ControlType]::Edit)}
$footer=FindControl 'Tabs' ([Windows.Automation.ControlType]::Button)
if($edit.Current.IsOffscreen -or $edit.Current.BoundingRectangle.Bottom -gt $footer.Current.BoundingRectangle.Top-3){throw 'Notes editor overlaps footer or is clipped'}
Write-Output 'Notes editor fits above the footer'
ClickButton 'Files'
$heading=FindControl 'Downloads' ([Windows.Automation.ControlType]::Text)
if(-not $heading -or $heading.Current.IsOffscreen){throw 'Downloads header is not visible'}
Write-Output 'Downloads tab opens'
ClickButton 'Media'
$arrow=FindControl 'Choose audio output' ([Windows.Automation.ControlType]::Button)
if(-not $arrow -or $arrow.Current.IsOffscreen){throw 'Speaker arrow is not visible'}
$before=(FindControl 'Tabs' ([Windows.Automation.ControlType]::Button)).Current.BoundingRectangle.Top
ClickButton 'Choose audio output'
$after=(FindControl 'Tabs' ([Windows.Automation.ControlType]::Button)).Current.BoundingRectangle.Top
$devices=@($window.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition) | Where-Object {$_.Current.ControlType -eq [Windows.Automation.ControlType]::Button -and $_.Current.Name -like 'Use *' -and -not $_.Current.IsOffscreen})
if($after -lt $before+20){throw 'Audio picker did not expand the island'}
if($devices.Count -eq 0){throw 'Audio picker did not show output devices'}
foreach($device in $devices){if($device.Current.BoundingRectangle.Bottom -gt $after-3){throw 'Audio output row overlaps the footer'}}
ClickButton 'Choose audio output'
Write-Output "Speaker arrow opens $($devices.Count) output devices inside the island and collapses cleanly"
Write-Output 'No note text, audio output selection, or saved preferences were changed'
