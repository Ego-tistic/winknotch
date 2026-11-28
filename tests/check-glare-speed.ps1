$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$static=[Reflection.BindingFlags]'Static,NonPublic'
$key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Software\BezelPlayer')
$saved=@{}
foreach($name in $key.GetValueNames()){$saved[$name]=@{Value=$key.GetValue($name);Kind=$key.GetValueKind($name)}}
$window=$null
try{
    $key.SetValue('AnimationSpeed',100,[Microsoft.Win32.RegistryValueKind]::DWord)
    $window=[Activator]::CreateInstance($type,$true)
    $sliders=$type.GetField('animationSpeedSliders',$instance).GetValue($window)
    $sliders[0].Value=150
    $duration=$type.GetMethod('AnimationDuration',$static).Invoke($null,@(300.0))
    if($duration.TotalMilliseconds -ne 200){throw 'Animation duration did not follow the speed slider'}
    $window.Close();$window=$null
    $window=[Activator]::CreateInstance($type,$true)
    $sliders=$type.GetField('animationSpeedSliders',$instance).GetValue($window)
    if($sliders[0].Value -ne 150){throw 'Animation speed did not survive restart'}
    $glare=$type.GetField('glare',$instance).GetValue($window)
    $glareType=$glare.GetType()
    $path=[Windows.Media.PathGeometry]::CreateFromGeometry((New-Object Windows.Media.RectangleGeometry ([Windows.Rect]::new(0,0,300,160)),20,20))
    $glare.SetTrack($path,300.0,160.0)
    $onRender=$glareType.GetMethod('OnRender',$instance)
    function CheckDrawing($drawing){
        if($drawing -is [Windows.Media.DrawingGroup]){foreach($child in $drawing.Children){CheckDrawing $child}}
        elseif($drawing -is [Windows.Media.GeometryDrawing]){
            $bounds=$drawing.Geometry.Bounds
            $tl=($bounds.Right -le 55.01 -and $bounds.Bottom -le 45.01)
            $br=($bounds.Left -ge 244.99 -and $bounds.Top -ge 114.99)
            if(-not ($tl -or $br)){throw 'Glare escaped the top-left and bottom-right corners'}
            $script:lineCount++
        }
    }
    $positions=@(-200,0,150,300,500)
    $first=$null;$last=$null
    foreach($x in $positions){foreach($y in $positions){
        $glare.Frame([Windows.Point]::new($x,$y),1.0,1.0)
        $location=$glareType.GetField('location',$instance).GetValue($glare)
        if($null -eq $first){$first=$location};$last=$location
        $visual=New-Object Windows.Media.DrawingVisual
        $context=$visual.RenderOpen()
        $null=$onRender.Invoke($glare,@($context.PSObject.BaseObject))
        $context.Close()
        $script:lineCount=0
        CheckDrawing $visual.Drawing
        if($script:lineCount -eq 0){throw 'Corner glare disappeared'}
    }}
    if([Math]::Abs($first-$last) -lt .1){throw 'Cursor no longer affects the glare'}
    Write-Output 'Glare stays in the two requested corners while following the cursor; animation speed scales duration and survives restart'
}finally{
    if($window){$window.Close()}
    foreach($name in $key.GetValueNames()){if(-not $saved.ContainsKey($name)){$key.DeleteValue($name)}}
    foreach($name in $saved.Keys){$key.SetValue($name,$saved[$name].Value,$saved[$name].Kind)}
    $key.Close()
}
