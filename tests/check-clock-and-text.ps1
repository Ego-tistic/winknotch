$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$static=[Reflection.BindingFlags]'Static,NonPublic'
$key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\BezelPlayer')
$saved=@{}
foreach($name in $key.GetValueNames()){$saved[$name]=@{Value=$key.GetValue($name);Kind=$key.GetValueKind($name)}}
$window=$null
try {
    $key.SetValue('UseCustomTextColor',0,[Microsoft.Win32.RegistryValueKind]::DWord)
    $window=[Activator]::CreateInstance($type,$true)
    $actions=$type.GetField('clockActions',$flags).GetValue($window)
    $toggle=$type.GetField('clockToolsToggle',$flags).GetValue($window)
    if($actions.Visibility -ne 'Collapsed' -or  $toggle.Content.Text -ne "expand`n⌄"){throw 'Clock tools are not initially hidden'}
    if($toggle.Background.Color.A -ne 0 -or $toggle.BorderThickness.Left -ne 0){throw 'Clock expansion button has visible edges'}
    $type.GetMethod('ToggleClockTools',$flags).Invoke($window,@())
    if($actions.Visibility -ne 'Visible' -or  $toggle.Content.Text -ne "⌃`ncollapse"){throw 'Clock tool expansion failed'}
    $type.GetMethod('OpenStopwatch',$flags).Invoke($window,@())
    $stopwatch=$type.GetField('stopwatch',$flags).GetValue($window)
    $stopwatch.Start()
    $due=[DateTime]::Now.AddMinutes(30)
    $type.GetField('alarmAt',$flags).SetValue($window,$due)
    $type.GetMethod('ToggleClockTools',$flags).Invoke($window,@())
    if(-not $stopwatch.IsRunning){throw 'Collapsing tools stopped the stopwatch'}
    if($type.GetField('clockToolIndex',$flags).GetValue($window) -ne 0 -or $actions.Visibility -ne 'Collapsed'){throw 'Collapsed tools did not return to clock'}
    if($type.GetField('alarmAt',$flags).GetValue($window) -ne $due){throw 'Collapsing tools changed the timer'}
    $cycle=$type.GetMethod('NextIslandTab',$flags)
    $visited=@(); $page=0; for($i=0;$i -lt 6;$i++){if($visited -contains $page){throw 'Tab cycle repeated before visiting every tab'};$visited+=$page;$next=$cycle.Invoke($window,@($page,1));if($cycle.Invoke($window,@($next,-1)) -ne $page){throw 'Tab cycling directions disagree'};$page=$next};if($page -ne 0 -or @($visited | Sort-Object -Unique).Count -ne 6){throw 'Tab cycling omitted a tab'}
    $background=$type.GetField('customThemeColor',$flags).GetValue($window)
    $textToggle=$type.GetField('inlineTextColorToggle',$flags).GetValue($window)
    $textToggle.IsChecked=$true
    $controls=$type.GetField('inlineTextColorControls',$flags).GetValue($window)
    $controls.Hex.Text='#F2B5D4'
    $event=New-Object Windows.Input.KeyboardFocusChangedEventArgs ([Windows.Input.Keyboard]::PrimaryDevice),0,$controls.Hex,$null
    $event.RoutedEvent=[Windows.Input.Keyboard]::LostKeyboardFocusEvent
    $controls.Hex.RaiseEvent($event)
    if($type.GetField('largeClock',$flags).GetValue($window).Foreground.Color.ToString() -ne '#FFF2B5D4'){throw 'Custom text color did not update clock'}
    if($type.GetField('customThemeColor',$flags).GetValue($window) -ne $background){throw 'Text color changed the island background'}
    $type.GetMethod('SelectTheme',$flags).Invoke($window,@(1))
    if($type.GetField('largeClock',$flags).GetValue($window).Foreground.Color.ToString() -ne '#FFF2B5D4'){throw 'Theme change lost custom text color'}
    $window.Close();$window=$null
    $window=[Activator]::CreateInstance($type,$true)
    if(-not $type.GetField('useCustomTextColor',$flags).GetValue($window) -or $type.GetField('largeClock',$flags).GetValue($window).Foreground.Color.ToString() -ne '#FFF2B5D4'){throw 'Custom text did not survive restart'}
    $type.GetField('inlineTextColorToggle',$flags).GetValue($window).IsChecked=$false
    if($type.GetField('largeClock',$flags).GetValue($window).Foreground.Color.ToString() -ne '#FF101419'){throw 'Automatic text contrast did not restore'}
    Write-Output 'Clock expansion, borderless control, timer preservation, tab cycling, and custom text persistence passed'
}finally{
    if($window){$window.Close()}
    foreach($name in $key.GetValueNames()){if(-not $saved.ContainsKey($name)){$key.DeleteValue($name)}}
    foreach($name in $saved.Keys){$key.SetValue($name,$saved[$name].Value,$saved[$name].Kind)}
    $key.Close()
}
