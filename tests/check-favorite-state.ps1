$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$static=[Reflection.BindingFlags]'Static,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$glyph=$type.GetMethod('AppleFavoriteGlyph',$static)
if($glyph.Invoke($null,@([char]::ConvertFromUtf32(0x1002c3))) -ne $true){throw 'Filled Apple star not recognized'}
if($glyph.Invoke($null,@([char]::ConvertFromUtf32(0x1002c2))) -ne $false){throw 'Outline Apple star not recognized'}
if($null -ne $glyph.Invoke($null,@('Unknown'))){throw 'Unknown icon should not be guessed'}
$window=[Activator]::CreateInstance($type,$true)
try{
    $type.GetField('favoriteState',$instance).SetValue($window,$true)
    $null=$type.GetMethod('UpdateFavorite',$instance).Invoke($window,@($true))
    $star=$type.GetField('favorite',$instance).GetValue($window)
    if([string]$star.Content -ne [string][char]0x2605){throw 'Liked song is not displayed with a filled star'}
    if($star.Foreground.Color.ToString() -notin @('#FFFFD377','#FF8B610B')){throw 'Liked star is not gold'}
    $type.GetField('favoriteState',$instance).SetValue($window,$false)
    $null=$type.GetMethod('UpdateFavorite',$instance).Invoke($window,@($true))
    if([string]$star.Content -ne [string][char]0x2606){throw 'Unliked song is not displayed with an outline star'}
    Write-Output 'Filled/outline Apple icons, unknown state, and gold star rendering passed'
}finally{$window.Close()}
$process=Get-Process AppleMusic -ErrorAction SilentlyContinue | Where-Object MainWindowHandle -ne 0 | Select-Object -First 1
if($process){
    $apple=[Windows.Automation.AutomationElement]::FromHandle($process.MainWindowHandle)
    $bar=$apple.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'LCD'))
    if($bar){
        $title=$bar.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'ScrollingText'))
        $button=$bar.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'Favorite'))
        if($title -and $button){
            $icon=$type.GetMethod('ReadAppleFavoriteIcon',$static).Invoke($null,@($button.PSObject.BaseObject))
            $actual=$type.GetMethod('ReadFavorite',$static).Invoke($null,@('AppleMusic',$title.Current.Name,$false))
            if($null -eq $icon -or $actual -ne $icon){throw 'Live Apple Music favorite state did not match its icon'}
            Write-Output "Live Apple Music state matches its star icon (favorited: $actual); no library changes made"
        }
    }
}
