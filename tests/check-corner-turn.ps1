$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$static=[Reflection.BindingFlags]'Static,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$outline=$type.GetMethod('CornerTurnOutline',$static)
foreach($left in @($true,$false)){foreach($top in @($true,$false)){
    for($i=0;$i -le 20;$i++){
        $phase=$i/20.0
        $width=37+227*(1-$phase)
        $height=37+227*$phase
        $shape=$outline.Invoke($null,@($width,$height,$left,$top))
        if([Math]::Abs($shape.Bounds.Width-$width) -gt .01 -or [Math]::Abs($shape.Bounds.Height-$height) -gt .01){throw 'Turning shape left its expected bounds'}
        foreach($point in @([Windows.Point]::new(5,5),[Windows.Point]::new($width-5,5),[Windows.Point]::new(5,$height-5))){
            $x=if($left){$point.X}else{$width-$point.X}
            $y=if($top){$point.Y}else{$height-$point.Y}
            if(-not $shape.FillContains([Windows.Point]::new($x,$y))){throw 'Turning island lost contact along an arm'}
        }
        if($width -gt 80 -and $height -gt 80){
            $x=if($left){$width-5}else{5}
            $y=if($top){$height-5}else{5}
            if($shape.FillContains([Windows.Point]::new($x,$y))){throw 'Turning shape became a rectangle instead of bending around the corner'}
        }
    }
}}
$window=[Activator]::CreateInstance($type,$true)
try{
    $edgeType=$type.GetNestedType('DockEdge',[Reflection.BindingFlags]::NonPublic)
    $type.GetField('monitor',$instance).SetValue($window,[Windows.Rect]::new(0,0,1920,1080))
    foreach($pair in @(@('Top','Left'),@('Left','Top'),@('Top','Right'),@('Right','Top'),@('Bottom','Left'),@('Left','Bottom'),@('Bottom','Right'),@('Right','Bottom'))){
        $from=[Enum]::Parse($edgeType,$pair[0]);$to=[Enum]::Parse($edgeType,$pair[1])
        $x=if($pair -contains 'Left'){0.0}else{1920.0}
        $y=if($pair -contains 'Top'){0.0}else{1080.0}
        $null=$type.GetMethod('BeginCornerTurn',$instance).Invoke($window,@($from,$to,[Windows.Point]::new($x,$y),100.0))
        if($type.GetField('cornerTurnStarted',$instance).GetValue($window) -ne 100){throw 'Adjacent edge drag did not start a corner turn'}
        $type.GetField('cornerTurnStarted',$instance).SetValue($window,[double]::NegativeInfinity)
    }
    Write-Output 'All four corner shapes stay connected and bend through the turn; transitions start in both directions'
}finally{$window.Close()}
