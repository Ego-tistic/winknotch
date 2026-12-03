$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$static=[Reflection.BindingFlags]'Static,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$edgeType=$type.GetNestedType('DockEdge',[Reflection.BindingFlags]::NonPublic)
$recoil=$type.GetMethod('RecoilOutline',$static)
foreach($edge in @('Top','Bottom','Left','Right')){
    $side=$edge -in @('Left','Right')
    $width=if($side){37.0}else{264.0}
    $height=if($side){264.0}else{37.0}
    $value=[Enum]::Parse($edgeType,$edge)
    $outPoint=switch($edge){'Top'{[Windows.Point]::new($width/2,-20)} 'Bottom'{[Windows.Point]::new($width/2,$height+20)} 'Left'{[Windows.Point]::new(-20,$height/2)} 'Right'{[Windows.Point]::new($width+20,$height/2)}}
    $skinPoint=switch($edge){'Top'{[Windows.Point]::new($width/2,1)} 'Bottom'{[Windows.Point]::new($width/2,$height-1)} 'Left'{[Windows.Point]::new(1,$height/2)} 'Right'{[Windows.Point]::new($width-1,$height/2)}}
    $start=$recoil.Invoke($null,@($width,$height,0.0,$value,58.0))
    $snap=$recoil.Invoke($null,@($width,$height,.28,$value,58.0))
    $settled=$recoil.Invoke($null,@($width,$height,1.0,$value,58.0))
    if(-not $start.FillContains($outPoint)){throw 'Released contact did not retain its stretch'}
    if($snap.FillContains($skinPoint)){throw 'Released contact did not overshoot inward like rubber'}
    if(-not $settled.FillContains($skinPoint)){throw 'Rubber recoil did not settle back into the pill'}
    foreach($shape in @($start,$snap,$settled)){
        if(-not $shape.FillContains([Windows.Point]::new($width/2,$height/2))){throw 'Recoil removed the island body'}
    }
}
$window=[Activator]::CreateInstance($type,$true)
try{
    $particles=$type.GetField('detachmentParticles',$instance).GetValue($window)
    $particles.Frame([Windows.Rect]::new(30,80,264,37),[Enum]::Parse($edgeType,'Top'),.3)
    $visual=New-Object Windows.Media.DrawingVisual
    $context=$visual.RenderOpen()
    $null=$particles.GetType().GetMethod('OnRender',$instance).Invoke($particles,@($context.PSObject.BaseObject))
    $context.Close()
    if($visual.Drawing.Bounds.IsEmpty){throw 'Detachment particle burst was not drawn'}
    $particles.Frame([Windows.Rect]::new(30,80,264,37),[Enum]::Parse($edgeType,'Top'),1.0)
    Write-Output 'Released contact stretches, recoils inward, settles, and retains the body on all edges; detachment particles render'
}finally{$window.Close()}
