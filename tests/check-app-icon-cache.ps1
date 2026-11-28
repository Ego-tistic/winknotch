$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path artifacts/WinKnotch.exe).Path)
$type=$assembly.GetType('PlayerWindow')
$static=[Reflection.BindingFlags]'Static,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$read=$type.GetMethod('ReadCachedAppIcon',$static)
$cachePath=$type.GetMethod('AppIconCachePath',$static)
$target=[string](Join-Path (Resolve-Path tests/output).Path ('icon-cache-check-'+[Guid]::NewGuid().ToString('N')+'.exe'))
$cache=$cachePath.Invoke($null,@($target))
$window=$null
try {
    Copy-Item -LiteralPath artifacts/WinKnotch.exe -Destination $target
    $first=$read.Invoke($null,@($target))
    if($null -eq $first -or -not $first.IsFrozen -or -not (Test-Path -LiteralPath $cache)){throw 'Icon was not extracted and cached'}
    [IO.File]::WriteAllText($cache,'corrupted cache check')
    $recovered=$read.Invoke($null,@($target))
    if($null -eq $recovered){throw 'Invalid cache did not fall back to icon extraction'}
    Remove-Item -LiteralPath $target
    $cached=$read.Invoke($null,@($target))
    if($null -eq $cached -or -not $cached.IsFrozen -or $cached.PixelWidth -ne $first.PixelWidth){throw 'Warm icon cache failed without the original executable'}
    $file=[IO.File]::Open($cache,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
    $file.Dispose()
    $window=[Activator]::CreateInstance($type,$true)
    $type.GetField('appClosing',$instance).SetValue($window,$true)
    $entryType=$type.GetNestedType('AppEntry',[Reflection.BindingFlags]'NonPublic')
    $entry=[Activator]::CreateInstance($entryType,$true)
    $entryType.GetField('Name').SetValue($entry,'Icon update check')
    $entryType.GetField('Target').SetValue($entry,$target)
    $tile=$type.GetMethod('AppTile',$instance).Invoke($window,@($entry,$true))
    $logo=$tile.Children[0].Children[1]
    $entryType.GetProperty('Icon').SetValue($entry,$cached,$null)
    $tile.Measure((New-Object Windows.Size 80,80))
    $tile.Arrange((New-Object Windows.Rect 0,0,80,80))
    $tile.UpdateLayout()
    if($null -eq $logo.Source){throw 'App tile did not receive its icon in place'}
    Write-Output 'Icon disk cache, corrupt-cache recovery, file-handle release, and in-place UI updates passed'
}finally{
    if($window){$window.Close()}
    if(Test-Path -LiteralPath $target){Remove-Item -LiteralPath $target}
    if(Test-Path -LiteralPath $cache){Remove-Item -LiteralPath $cache}
}
