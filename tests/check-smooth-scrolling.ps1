$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$player=[Activator]::CreateInstance($type,$true)
$hostWindow=New-Object Windows.Window
$viewer=New-Object Windows.Controls.ScrollViewer
$viewer.Width=240;$viewer.Height=200
$viewer.Content=New-Object Windows.Controls.Border
$viewer.Content.Height=1600
$hostWindow.Content=$viewer
try{
    $type.GetMethod('EnableSmoothScrolling',$flags).Invoke($player,@($viewer.PSObject.BaseObject))
    $hostWindow.Show();$hostWindow.UpdateLayout()
    $wheel=New-Object Windows.Input.MouseWheelEventArgs ([Windows.Input.Mouse]::PrimaryDevice),0,(-120)
    $wheel.RoutedEvent=[Windows.UIElement]::PreviewMouseWheelEvent
    $viewer.RaiseEvent($wheel)
    if(-not $wheel.Handled -or $viewer.VerticalOffset -ne 0){throw 'Wheel input should start motion without an immediate jump'}
    $animate=$type.GetMethod('AnimateScrolling',$flags)
    $previous=0.0;$movingFrames=0
    for($i=0;$i -lt 90;$i++){
        $null=$animate.Invoke($player,@(1.0/60))
        $viewer.UpdateLayout()
        $offset=$viewer.VerticalOffset
        if($offset -lt $previous -or $offset -gt $viewer.ScrollableHeight){throw 'Scroll movement reversed or exceeded bounds'}
        if($offset -gt $previous){$movingFrames++}
        $previous=$offset
    }
    if($movingFrames -lt 8 -or $previous -le 0){throw 'Scrolling did not animate across multiple frames'}
    $expected=if([Windows.SystemParameters]::WheelScrollLines -lt 0){$viewer.ViewportHeight}else{[Math]::Max(1,[Windows.SystemParameters]::WheelScrollLines)*18}
    if([Math]::Abs($previous-$expected) -gt .1){throw 'Scrolling did not settle at its intended position'}
    $wheel=New-Object Windows.Input.MouseWheelEventArgs ([Windows.Input.Mouse]::PrimaryDevice),0,12000
    $wheel.RoutedEvent=[Windows.UIElement]::PreviewMouseWheelEvent
    $viewer.RaiseEvent($wheel)
    for($i=0;$i -lt 90;$i++){$null=$animate.Invoke($player,@(1.0/60));$viewer.UpdateLayout()}
    if($viewer.VerticalOffset -ne 0){throw 'Large wheel input did not settle at the top boundary'}
    Write-Output 'Wheel scrolling animates over multiple frames, settles accurately, and respects boundaries'
}finally{$hostWindow.Close();$player.Close()}
