$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class TabHotkeyProbe {
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr window,int id);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
'@
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$window=[Activator]::CreateInstance($type,$true)
try{
    $window.Show()
    $handle=$type.GetField('overlayHandle',$flags).GetValue($window)
    $foreground=[TabHotkeyProbe]::GetForegroundWindow()
    for($i=0;$i -lt 3;$i++){
        if([TabHotkeyProbe]::RegisterHotKey([IntPtr]::Zero,101,0x4002,[uint32](0x31+$i))){
            $null=[TabHotkeyProbe]::UnregisterHotKey([IntPtr]::Zero,101)
            throw "Ctrl+$($i+1) was not registered globally"
        }
        $type.GetField('settingsOpen',$flags).SetValue($window,$true)
        $null=[TabHotkeyProbe]::SendMessage($handle,0x312,[IntPtr](0x4250+$i),[IntPtr]::Zero)
        $expected=@(0,1,3)[$i]
        if($type.GetField('selectedTab',$flags).GetValue($window) -ne $expected){throw 'Global shortcut selected the wrong tab'}
        if(-not $type.GetField('tabsOpen',$flags).GetValue($window) -or $type.GetField('settingsOpen',$flags).GetValue($window)){throw 'Global shortcut did not open the selected tab'}
    }
    if([TabHotkeyProbe]::GetForegroundWindow() -ne $foreground){throw 'Switching tabs stole foreground focus'}
    $deadline=$type.GetField('shortcutCollapseAt',$flags).GetValue($window)
    $collapse=$type.GetMethod('CollapseShortcutTab',$flags)
    $null=$collapse.Invoke($window,@($deadline-.01))
    if(-not $type.GetField('tabsOpen',$flags).GetValue($window)){throw 'Shortcut tab collapsed before ten seconds'}
    $null=$collapse.Invoke($window,@($deadline))
    if($type.GetField('tabsOpen',$flags).GetValue($window)){throw 'Shortcut tab did not collapse after ten seconds'}
    if(-not $type.GetField('suppressHover',$flags).GetValue($window)){throw 'Hover would immediately reopen the island'}
    $null=[TabHotkeyProbe]::SendMessage($handle,0x312,[IntPtr]0x4250,[IntPtr]::Zero)
    $clock=$type.GetField('clock',$flags).GetValue($window)
    $remaining=$type.GetField('shortcutCollapseAt',$flags).GetValue($window)-$clock.Elapsed.TotalSeconds
    if($remaining -lt 9.5 -or $remaining -gt 10){throw 'A new shortcut did not restart the ten-second timeout'}
    $window.Close()
    for($i=0;$i -lt 3;$i++){
        if(-not [TabHotkeyProbe]::RegisterHotKey([IntPtr]::Zero,101,0x4002,[uint32](0x31+$i))){throw 'Tab shortcut was not released after closing'}
        $null=[TabHotkeyProbe]::UnregisterHotKey([IntPtr]::Zero,101)
    }
    Write-Output 'Global tab shortcuts select the correct page without stealing focus, collapse after ten seconds, restart their timeout, and release on close'
}finally{$window.Close();$null=[TabHotkeyProbe]::UnregisterHotKey([IntPtr]::Zero,101)}
