$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$window=[Activator]::CreateInstance($type,$true)
function SetField($name,$value){$type.GetField($name,$flags).SetValue($window,$value)}
function InvokeMethod($name,$values){$null=$type.GetMethod($name,$flags).Invoke($window,$values)}
try{
    SetField 'monitor' ([Windows.Rect]::new(0,0,1920,1080))
    SetField 'islandScale' 1.0
    SetField 'playing' $true
    SetField 'draggingIsland' $true
    $edgeType=$type.GetNestedType('DockEdge',[Reflection.BindingFlags]::NonPublic)
    SetField 'edge' ([Enum]::Parse($edgeType,'Floating'))
    foreach($left in @($true,$false)){foreach($top in @($true,$false)){
        $x=if($left){132.0}else{1788.0}
        $y=if($top){18.5}else{1061.5}
        SetField 'anchor' ([Windows.Point]::new($x,$y))
        InvokeMethod 'PositionWindow' @()
        for($i=0;$i -lt 90;$i++){InvokeMethod 'UpdateCornerJelly' @(1.0/60)}
        if($type.GetField('cornerJelly',$flags).GetValue($window) -lt .99){throw 'Corner contact did not deform the island'}
        InvokeMethod 'DrawFrame' @(10.0,(1.0/60))
        $frame=$type.GetField('islandFrame',$flags).GetValue($window)
        if($frame.Width -ge 264 -or $frame.Height -le 37){throw 'Corner contact did not compress and bulge'}
        if(($left -and $frame.Left -gt .1) -or (-not $left -and $frame.Right -lt 443.9)){throw 'Island did not conform to the horizontal corner boundary'}
        if(($top -and $frame.Top -gt .1) -or (-not $top -and $frame.Bottom -lt 545.9)){throw 'Island did not conform to the vertical corner boundary'}
        $shape=$type.GetField('panel',$flags).GetValue($window).Clip
        if($shape.Bounds.Width -le 0 -or $shape.Bounds.Height -le 0){throw 'Corner deformation produced an empty shape'}
    }}
    SetField 'anchor' ([Windows.Point]::new(960,540))
    for($i=0;$i -lt 90;$i++){InvokeMethod 'UpdateCornerJelly' @(1.0/60)}
    if($type.GetField('cornerJelly',$flags).GetValue($window) -gt .001){throw 'Island did not relax after leaving the corner'}
    Write-Output 'All four corners compress, bulge, stay against both boundaries, and relax away from the corner'
}finally{$window.Close()}
