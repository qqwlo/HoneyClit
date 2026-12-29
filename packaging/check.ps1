$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$release='release\1.24-beta'
$files=@('Honey Clit.exe','HoneyWarp.exe','sing-box.exe','libcronet.dll','Readme.txt','LICENSE','GPL-3.0.txt','LICENSE-Warp.txt','LICENSE-Flowseal.txt')
foreach($line in Get-Content "$release\SHA256SUMS.txt"){
 $hash,$name=$line -split '  ',2
 if((Get-FileHash -LiteralPath "$release\$name").Hash -ne $hash){throw 'Checksum'}
}
$exe=(Get-Item "$release\*-Setup-x64.exe").FullName
$a=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe))
$inner=$a.GetManifestResourceStream('Payload')
try{if((Get-FileHash -InputStream $inner).Hash -ne (Get-FileHash build/payload/HoneyClit.Client.exe).Hash){throw 'Payload mismatch'}}finally{$inner.Dispose()}
$test=Join-Path $env:LOCALAPPDATA 'Programs\HoneyClit\PackageTest'
if(Test-Path $test){throw 'Test folder is occupied'}
$src=Join-Path $env:TEMP ('Honey-Native-'+[Guid]::NewGuid().ToString('N'))
[IO.Compression.ZipFile]::ExtractToDirectory((Get-Item "$release\NativeWarp-Source.zip").FullName,$src)
$base=$PWD.Path
try{
 & {
  $start=$env:PATH,$env:GOPATH,$env:GOCACHE,$env:GOWORK,$env:CGO_ENABLED
  try{
   $env:PATH="$base\build\go\bin;"+$env:PATH
   $env:GOPATH="$base\build\go-work";$env:GOCACHE="$base\build\go-cache"
   & "$src\build.ps1" *> "$base\build\check-native.log"
  }finally{$env:PATH,$env:GOPATH,$env:GOCACHE,$env:GOWORK,$env:CGO_ENABLED=$start}
 }
}finally{Set-Location $base}
if((Get-FileHash "$src\HoneyWarp.exe").Hash -ne (Get-FileHash build/portable/HoneyWarp.exe).Hash){throw 'Transport hash mismatch'}
'Rebuilt NativeWarp from published sources OK'
foreach($name in 'go.mod','go.sum','main.go','profile.go','amnezia.go','register.go','warp_test.go','build.ps1','GPL-3.0.txt','LICENSE-Warp.txt','HoneyWarp.exe'){
 Remove-Item -LiteralPath (Join-Path $src $name)
}
[IO.Directory]::Delete($src)
$temp=Join-Path $env:TEMP ('Honey-Check-'+[Guid]::NewGuid().ToString('N'))
[IO.Compression.ZipFile]::ExtractToDirectory((Get-Item "$release\*-Portable-x64.zip").FullName,$temp)
if(Compare-Object $files @(Get-ChildItem -LiteralPath $temp -Force -Name)){throw 'Unexpected portable content'}
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$f\csc.exe" /nologo /target:exe /platform:x64 "/lib:$f\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /out:build\CheckFrame.exe tests\InstalledWindow.cs *> build/frame-compile.log
if($LASTEXITCODE){throw 'Frame compiler'}
function Test-Content($dir,$variant){
 foreach($file in $files){
  if((Get-FileHash -LiteralPath "$dir\$file").Hash -ne (Get-FileHash -LiteralPath "build\$variant\$file").Hash){throw "Mismatch $file"}
 }
 $runner=Join-Path $dir 'CheckFrame.exe'
 Copy-Item build/CheckFrame.exe $runner
 try{
  & $runner "$dir\Honey Clit.exe" $variant *> "build/frame-$variant.log"
  if($LASTEXITCODE){throw "Frame $variant"}
  Get-Content "build/frame-$variant.log" -Tail 2
 }finally{Remove-Item -LiteralPath $runner}
}
Test-Content $temp portable
foreach($file in $files){Remove-Item -LiteralPath (Join-Path $temp $file)}
[IO.Directory]::Delete($temp)
for($i=0;$i -lt 2;$i++){
 $p=Start-Process build/SetupTest.exe -WindowStyle Hidden -PassThru
 if(!$p.WaitForExit(35000) -or $p.ExitCode){throw 'Setup failed'}
 if(Compare-Object ($files+@('unins000.dat','unins000.exe')) @(Get-ChildItem -LiteralPath $test -Force -Name)){throw 'Unexpected installation contents'}
 Test-Content $test installer
}
$p=Start-Process "$test\unins000.exe" -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -WindowStyle Hidden -Wait -PassThru
Start-Sleep -Seconds 2
if($p.ExitCode -or (Test-Path $test) -or (Test-Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\HoneyClit.PackageTest_is1')){throw 'Removal incomplete'}
'Checksum, portable, damaged payload rejection, setup, reinstall and uninstall OK'
