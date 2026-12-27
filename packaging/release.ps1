$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$root=(Get-Location).Path
$version='1.19-beta'
& ./tools/history.ps1 -Version $version
$prefix="Honey-Clit-$version"
$out=Join-Path $root "release\$version"
New-Item -ItemType Directory -Force -Path build,$out|Out-Null
if((Get-Item $out).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid output directory'}
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$pin=@{
 'sing-box.exe'='60B7336156E510111D69EBE58A82D3CEF4F96450EE1C4AA65927BD2C4BF4F663'
 'libcronet.dll'='605AF9EFEB8DAEAB3926F6C3F34E0F075EDF31645E2952BE2E2A5DCA13A97FC2'
 'HoneyWarp.exe'='C9D0CD852EDDEB4D76605E7F98B2C4817BCBEF7DCD5FB759D791C051DB43B55A'
 'LICENSE'='BB3805862B583AEE73AD6F7805EC634747A37257A637A3069857843F05EA589C'
 'GPL-3.0.txt'='3972DC9744F6499F0F9B2DBF76696F2AE7AD8AF9B23DDE66D6AF86C9DFB36986'
 'LICENSE-Flowseal.txt'='FE3983A1E91206AD1A530BCFAE01FAD207020CB61882EDD62C1E3CB5F8D5D430'
 'LICENSE-Warp.txt'='DBCCF1E7177F9DEDD7267400A7C6116520DE3A11B7E2F63D47FD40E091034289'
}
$names=@('Honey Clit.exe','HoneyWarp.exe','sing-box.exe','libcronet.dll','Readme.txt','LICENSE','GPL-3.0.txt','LICENSE-Warp.txt','LICENSE-Flowseal.txt')
function Assert-CleanFile($path){
 $bytes=[IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $path))
 foreach($enc in @([Text.Encoding]::ASCII,[Text.Encoding]::Unicode)){
  $data=$enc.GetString($bytes)
  foreach($value in @($env:USERPROFILE,$env:COMPUTERNAME,$root,'\.codex\','pending-feed.url')){
   if($value.Length -gt 3 -and $data.IndexOf($value,[StringComparison]::OrdinalIgnoreCase) -ge 0){throw "Private marker in $path"}
  }
 }
}
function Write-PackageZip($folder,$items,$destination){
 $temp=$destination+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
 $zip=[IO.Compression.ZipFile]::Open($temp,[IO.Compression.ZipArchiveMode]::Create)
 try{foreach($item in $items){
  $file=Join-Path $folder $item
  if((Get-Item -LiteralPath $file).Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Redirected $item"}
  $entry=$zip.CreateEntry($item)
  $entry.LastWriteTime=[DateTimeOffset]::new(2026,1,1,0,0,0,[TimeSpan]::Zero)
  $stream=$entry.Open()
  try{$inputFile=[IO.File]::OpenRead((Resolve-Path -LiteralPath $file));try{$inputFile.CopyTo($stream)}finally{$inputFile.Dispose()}}finally{$stream.Dispose()}
 }}finally{$zip.Dispose()}
 Move-Item -LiteralPath $temp -Destination $destination -Force
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
if(!(Test-Path build/inno/ISCC.exe)){
 $download='build/inno711.exe'
 Invoke-WebRequest https://github.com/jrsoftware/issrc/releases/download/is-7_1_1/innosetup-7.1.1-x64.exe -OutFile $download
 if((Get-FileHash $download).Hash -ne '8A5A6711C3766A6E5FB74F280BA0E3551E719CE94538D901FDBD1F8F9920B3F0' -or (Get-AuthenticodeSignature $download).Status -ne 'Valid'){throw 'Invalid compiler'}
 $proc=Start-Process $download -ArgumentList ('/PORTABLE=1 /CURRENTUSER /DIR="'+$root+'\build\inno" /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOICONS /SP-') -WindowStyle Hidden -Wait -PassThru
 if($proc.ExitCode){throw 'Compiler unavailable'}
}
if((Get-FileHash build/inno/ISCC.exe).Hash -ne 'E0F9F1DC32032650C6629F6DEE41EB6D20BA140E4E3C07C25D8A24F9BA781644'){throw 'ISCC hash'}
foreach($variant in 'portable','installer'){
 & ./build.ps1 -Dev -DevFolder $variant *> "build/release-$variant.log"
 Copy-Item packaging/Readme.txt "build/$variant/" -Force
 foreach($file in $names){
  $path="build/$variant/$file"
  if($pin.ContainsKey($file)){
   if((Get-FileHash -LiteralPath $path).Hash -ne $pin[$file]){throw "Incorrect component $file"}
  }else{Assert-CleanFile $path}
 }
}
function New-Bootstrapper([bool]$test){
 $extra=@();$define=@();$label='Client';$target="$out\$prefix-Setup-x64.exe"
 if($test){$extra=@('/DCheckBuild');$define=@('/define:CHECK');$label='PackageTest';$target="$root\build\SetupTest.exe"}
 & ./build/inno/ISCC.exe @extra packaging/client.iss *> "build/iscc-$label.log"
 if($LASTEXITCODE){throw "ISCC $label"}
 $payload="build\payload\HoneyClit.$label.exe"
 $sha=(Get-FileHash $payload).Hash
 Set-Content build/hash.cs ('static class PayloadHash {internal const string Value="'+$sha+'";}') -Encoding ascii
 & "$framework\csc.exe" @define /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/lib:$framework\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:System.Xaml.dll /win32manifest:app.manifest /win32icon:Honey.ico /resource:Honey.ico,Earth /resource:packaging\Setup.xaml,Layout "/resource:$payload,Payload" "/out:$target" packaging\Setup.cs build\hash.cs *> "build/bootstrap-$label.log"
 if($LASTEXITCODE){throw "Bootstrapper $label"}
}
New-Bootstrapper $true
New-Bootstrapper $false
$native=@('go.mod','go.sum','main.go','profile.go','amnezia.go','register.go','warp_test.go')
$source='build/native-source'
New-Item -ItemType Directory -Force $source|Out-Null
foreach($file in $native){Copy-Item -LiteralPath "NativeWarp/$file" -Destination $source -Force}
Copy-Item packaging/native-build.ps1 "$source/build.ps1" -Force
Copy-Item dist/GPL-3.0.txt,Vendor/LICENSE-Warp.txt $source -Force
$native+=@('build.ps1','GPL-3.0.txt','LICENSE-Warp.txt')
foreach($file in $native){Assert-CleanFile "$source/$file"}
Write-PackageZip $source $native "$out\NativeWarp-Source.zip"
Write-PackageZip build/portable $names "$out\$prefix-Portable-x64.zip"
$artifacts=@("$prefix-Setup-x64.exe","$prefix-Portable-x64.zip",'NativeWarp-Source.zip')
Write-PackageZip build/installer $names "$out\$prefix-Client-x64.zip"
$artifacts+="$prefix-Client-x64.zip"
$key=[Security.Cryptography.CngKey]::Open('HoneyClit.Release.v1')
$rsa=[Security.Cryptography.RSACng]::new($key)
$sha=[Security.Cryptography.SHA256]::Create()
try{
 if([Convert]::ToBase64String($rsa.ExportParameters($false).Modulus) -cne (Get-Content packaging/update.pub -Raw).Trim()){throw 'Update key mismatch'}
 foreach($edition in 'Portable','Client'){
  $file="$prefix-$edition-x64.zip"
  $digest=$sha.ComputeHash([IO.File]::ReadAllBytes("$out\$file"))
  $msg=[Text.Encoding]::ASCII.GetBytes($file+[char]10+[Convert]::ToBase64String($digest))
  $sig=$rsa.SignData($msg,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
  [IO.File]::WriteAllBytes("$out\$file.sig",$sig)
  $artifacts+="$file.sig"
 }
}finally{$sha.Dispose();$rsa.Dispose();$key.Dispose()}
$artifacts|ForEach-Object { (Get-FileHash -LiteralPath "$out\$_").Hash.ToLowerInvariant()+'  '+$_ }|Set-Content "$out\SHA256SUMS.txt" -Encoding ascii
if(Compare-Object ($artifacts+@('SHA256SUMS.txt')) @(Get-ChildItem -LiteralPath $out -Force -Name)){throw 'Unexpected output files'}
Get-ChildItem $out|Select-Object Name,Length
