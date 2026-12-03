$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$edgeType=$type.GetNestedType('DockEdge',[Reflection.BindingFlags]::NonPublic)
$window=[Activator]::CreateInstance($type,$true)
function SetField($name,$value){$type.GetField($name,$flags).SetValue($window,$value)}
try{
    $static=[Reflection.BindingFlags]'Static,NonPublic'
    $peeling=$type.GetMethod('PeelingOutline',$static)
    $previous=0.0
    for($pull=.6;$pull -le 41;$pull+=1){
        $p=$pull/41.0;$peel=$p*$p*(3-2*$p)
        $shape=$peeling.Invoke($null,@(264.0,37.0,0.0,$peel,$pull))
        $tip=[Windows.Media.PathGeometry]::CreateFromGeometry($shape).Figures[0].StartPoint.X
        if($pull -lt 1 -and $tip -gt .1){throw 'Pointed shoulders disappeared at the start of pulling'}
        if($tip -lt $previous -or $tip-$previous -gt 6){throw 'Shoulders did not retreat continuously from outside inward'}
        $previous=$tip
    }
    $hourglass=$peeling.Invoke($null,@(264.0,37.0,0.0,1.0,41.0))
    $slices=@()
    foreach($y in @(-39.0,-17.0,25.0)){
        $count=0
        for($x=0;$x -lt 264;$x++){if($hourglass.FillContains([Windows.Point]::new($x,$y))){$count++}}
        $slices+=$count
    }
    if($slices[1] -ge $slices[0]*.75 -or $slices[1] -ge $slices[2]*.75 -or $slices[1] -lt 264*.25){throw 'Pull-off does not have a soft hourglass waist between broad ends'}
    SetField 'monitor' ([Windows.Rect]::new(0,0,1920,1080))
    SetField 'playing' $true
    SetField 'draggingIsland' $true
    SetField 'anchor' ([Windows.Point]::new(960,540))
    foreach($edge in @('Top','Bottom','Left','Right')){
        SetField 'edge' ([Enum]::Parse($edgeType,$edge))
        foreach($pull in @(0,10,20,30,40,41,50,58)){
            SetField 'tension' ([double]$pull)
            $null=$type.GetMethod('DrawFrame',$flags).Invoke($window,@(10.0,.016))
            $panel=$type.GetField('panel',$flags).GetValue($window)
            $baseWidth=if($edge -in @('Left','Right')){37.0}else{264.0}
            $baseHeight=if($edge -in @('Left','Right')){264.0}else{37.0}
            if($panel.Width/$baseWidth -lt .919 -or $panel.Height/$baseHeight -lt .919){throw 'Pull-off shrank the island by more than eight percent'}
            $ratio=$panel.Clip.GetArea()/($panel.Width*$panel.Height)
            if($ratio -lt .35){throw "Most of the body disappears during $edge pull ($pull): visible fraction $ratio"}
        }
    }
    SetField 'tension' 0.0
    SetField 'edge' ([Enum]::Parse($edgeType,'Floating'))
    foreach($edge in @('Top','Bottom','Left','Right')){
        SetField 'rippleEdge' ([Enum]::Parse($edgeType,$edge))
        SetField 'rippleStarted' 10.0
        foreach($elapsed in @(0,.05,.15,.3,.6,.95)){
            $null=$type.GetMethod('DrawFrame',$flags).Invoke($window,@((10+$elapsed),.016))
            $panel=$type.GetField('panel',$flags).GetValue($window)
            if($panel.Clip.GetArea()/($panel.Width*$panel.Height) -lt .5){throw 'Detached ripple lost most of the body'}
        }
    }
    Write-Output 'Pull-off retains at least 92 percent of each dimension; body stays visible through detachment from all four edges'
}finally{$window.Close()}
