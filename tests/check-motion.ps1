param([string]$AssemblyPath='artifacts/WinKnotch.exe',[switch]$Baseline)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$type=$assembly.GetType('PlayerWindow')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
if(-not $Baseline){
    $spring=$type.GetMethod('SpringToward',$flags)
    foreach($fps in @(30,60,120,144)){
        $value=0.0;$velocity=0.0
        for($i=0;$i -lt $fps;$i++){
            $argsMotion=[object[]]@($value,1.0,$velocity,16.0,(1.0/$fps))
            $next=[double]$spring.Invoke($null,$argsMotion);$velocity=[double]$argsMotion[2]
            if($next -lt $value -or $next -gt 1){throw 'Expansion overshot or reversed'}
            $value=$next
        }
        if($value -ne 1 -or $velocity -ne 0){throw "Animation did not settle at $fps FPS"}
    }
    $step=[object[]]@(0.0,1.0,0.0,16.0,0.1)
    $value=[double]$spring.Invoke($null,$step);$velocity=[double]$step[2]
    for($i=0;$i -lt 120;$i++){
        $step=[object[]]@($value,0.0,$velocity,16.0,(1.0/120))
        $value=[double]$spring.Invoke($null,$step);$velocity=[double]$step[2]
        if($value -lt 0 -or $value -gt 1){throw 'Interrupted animation left its bounds'}
    }
    if($value -ne 0){throw 'Interrupted expansion did not collapse completely'}
    Write-Output 'Expansion settles at 30/60/120/144 FPS; interrupted motion stays bounded and settles'
}
$glareType=$type.GetNestedType('EdgeGlare',[Reflection.BindingFlags]::NonPublic)
$glare=[Activator]::CreateInstance($glareType,$true)
$setTrack=$glareType.GetMethod('SetTrack')
$path=[Windows.Media.PathGeometry]::CreateFromGeometry([Windows.Media.Geometry]::Parse('M 0,0 C 40,0 20,30 40,30 L 260,30 C 280,30 260,0 300,0 L 300,140 Q 300,160 280,160 L 20,160 Q 0,160 0,140 Z'))
for($i=0;$i -lt 10;$i++){$null=$setTrack.Invoke($glare,@($path,300.0,160.0))}
$watch=[Diagnostics.Stopwatch]::StartNew()
for($i=0;$i -lt 200;$i++){$null=$setTrack.Invoke($glare,@($path,300.0,160.0))}
$watch.Stop()
Write-Output ('Glare path update: {0:N3} ms average' -f ($watch.Elapsed.TotalMilliseconds/200))
if(-not $Baseline){
    $pointMethod=$glareType.GetMethod('TrackPoint',[Reflection.BindingFlags]'Instance,NonPublic')
    for($i=0;$i -lt 100;$i++){
        $fraction=$i/100.0
        $expected=New-Object Windows.Point
        $tangent=New-Object Windows.Point
        $path.GetPointAtFractionLength($fraction,[ref]$expected,[ref]$tangent)
        $actual=$pointMethod.Invoke($glare,@($fraction))
        if(($actual-$expected).Length -gt 1){throw 'Cached glare path deviates from the island outline'}
    }
    function PumpFrames {
        $frame=New-Object Windows.Threading.DispatcherFrame
        $timer=New-Object Windows.Threading.DispatcherTimer
        $timer.Interval=[TimeSpan]::FromMilliseconds(300)
        $timer.add_Tick({$frame.Continue=$false;$timer.Stop()}.GetNewClosure())
        $timer.Start()
        [Windows.Threading.Dispatcher]::PushFrame($frame)
    }
    $instance=[Reflection.BindingFlags]'Instance,NonPublic'
    $window=[Activator]::CreateInstance($type,$true)
    try{
        $clock=$type.GetField('clock',$instance).GetValue($window)
        $type.GetField('revealUntil',$instance).SetValue($window,$clock.Elapsed.TotalSeconds+3)
        $window.Show()
        PumpFrames
        if($type.GetField('progress',$instance).GetValue($window) -le 0){throw 'Rendered frames did not animate expansion'}
        $window.Close()
        $lastFrame=$type.GetField('lastFrame',$instance).GetValue($window)
        PumpFrames
        if($type.GetField('lastFrame',$instance).GetValue($window) -ne $lastFrame){throw 'Rendering callback remained attached after closing'}
    }finally{$window.Close()}
    Write-Output 'Cached glare follows the outline; live rendering animates and detaches cleanly on close'
}
