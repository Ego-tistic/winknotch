$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$create=$type.GetMethod('Control',$flags)
$magnify=$type.GetMethod('MagnifyButtonGroup',$flags)
function Pump([int]$milliseconds){
    $frame=New-Object Windows.Threading.DispatcherFrame
    $timer=New-Object Windows.Threading.DispatcherTimer
    $timer.Interval=[TimeSpan]::FromMilliseconds($milliseconds)
    $timer.add_Tick({$timer.Stop();$frame.Continue=$false}.GetNewClosure())
    $timer.Start();[Windows.Threading.Dispatcher]::PushFrame($frame)
}
function CheckOverlap($buttons,$parent){
    $rectangles=@($buttons | ForEach-Object{
        $face=$_.Template.FindName('ButtonFace',$_)
        $face.TransformToAncestor($parent).TransformBounds([Windows.Rect]::new($face.RenderSize))
    })
    for($i=0;$i -lt $rectangles.Count;$i++){for($j=$i+1;$j -lt $rectangles.Count;$j++){
        if($rectangles[$i].IntersectsWith($rectangles[$j])){throw "Buttons $i and $j overlap during hover"}
    }}
}
$window=New-Object Windows.Window
$window.Width=420;$window.Height=280
try{
    foreach($mode in @(
        @{Name='Media';Width=44;Height=32;Margin=[Windows.Thickness]::new(3,0,3,0);Grid=$false},
        @{Name='Side media';Width=36;Height=32;Margin=[Windows.Thickness]::new(3,0,3,0);Grid=$false},
        @{Name='Clock tool actions';Width=98;Height=32;Margin=[Windows.Thickness]::new(8,0,8,0);Grid=$false},
        @{Name='App grid';Width=76;Height=76;Margin=[Windows.Thickness]::new(4,3,4,3);Grid=$true}
    )){
        $panel=if($mode.Grid){New-Object Windows.Controls.WrapPanel}else{New-Object Windows.Controls.StackPanel}
        if(-not $mode.Grid){$panel.Orientation='Horizontal'}
        $panel.Width=if($mode.Grid){252}else{360};$panel.HorizontalAlignment='Center';$panel.VerticalAlignment='Center'
        $buttons=@()
        $count=if($mode.Grid){6}else{3}
        for($i=0;$i -lt $count;$i++){
            $button=$create.Invoke($null,@("Button $i","Button $i",[Action]{}))
            $button.Width=$mode.Width;$button.Height=$mode.Height;$button.Margin=$mode.Margin
            $null=$panel.Children.Add($button);$buttons+=$button
        }
        $window.Content=$panel;$window.Show();$window.UpdateLayout()
        foreach($button in $buttons){
            $null=$magnify.Invoke($null,@($button,$true))
            Pump 50;CheckOverlap $buttons $panel
            Pump 200;CheckOverlap $buttons $panel
        }
        Write-Output "$($mode.Name) stays separated during hover and rapid transitions"
    }
    $panel=New-Object Windows.Controls.StackPanel
    $panel.Orientation='Horizontal';$panel.HorizontalAlignment='Center';$panel.VerticalAlignment='Center'
    $buttons=@()
    for($i=0;$i -lt 3;$i++){
        $button=$create.Invoke($null,@("App $i","App $i",[Action]{}))
        $button.Width=52;$button.Height=65;$button.Margin=[Windows.Thickness]::new(9,2,9,2)
        $button.RenderTransformOrigin=[Windows.Point]::new(.5,1)
        $group=New-Object Windows.Media.TransformGroup
        $group.Children.Add((New-Object Windows.Media.ScaleTransform))
        $group.Children.Add((New-Object Windows.Media.TranslateTransform))
        $button.RenderTransform=$group
        $null=$panel.Children.Add($button);$buttons+=$button
    }
    $window.Content=$panel;$window.UpdateLayout()
    foreach($button in $buttons){
        $null=$magnify.Invoke($null,@($button,$true))
        $null=$type.GetMethod('AnimateDockApp',$flags).Invoke($null,@($button,$true))
    }
    Pump 450;CheckOverlap $buttons $panel
    Write-Output 'Dock magnification stays separated without double scaling'
}finally{$window.Close()}
