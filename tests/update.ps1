param([switch]$Online)
$ErrorActionPreference='Stop'
Set-Location "$PSScriptRoot\.."
$release=(Resolve-Path 'release\1.01-beta').Path
$f="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
foreach($kind in 'Client','Portable'){
 $dir=Join-Path (Resolve-Path build).Path ('probe-'+[guid]::NewGuid().ToString('N'))
 New-Item -ItemType Directory -Path $dir|Out-Null
 $flags=@()
 if($kind -eq 'Portable'){$flags+= '/define:PORTABLE'}
 foreach($name in 'HoneyWarp.exe','sing-box.exe','libcronet.dll','Readme.txt','LICENSE','GPL-3.0.txt','LICENSE-Warp.txt','LICENSE-Flowseal.txt'){Set-Content -LiteralPath (Join-Path $dir $name) -Value 'before'}
 $exe=Join-Path $dir 'Honey Clit.exe'
 & "$f\csc.exe" @flags /nologo /target:exe /platform:x64 /codepage:65001 "/lib:$f\WPF" /r:System.Net.Http.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll /resource:packaging\update.pub,UpdateKey "/out:$exe" Updates.cs tests\UpdateProbe.cs *> build/probe-compile.log
 if($LASTEXITCODE){throw 'compile failed'}
 $params=@($release)
 if($Online){$params+='online'}
 & $exe @params *> "build/probe-$kind.log"
 if($LASTEXITCODE){throw "Update failed $kind"}
 $expected=if($kind -eq 'Portable'){'build/portable/Honey Clit.exe'}else{'build/installer/Honey Clit.exe'}
 if((Get-FileHash $exe).Hash -ne (Get-FileHash $expected).Hash){throw 'edition mismatch'}
 Get-Content "build/probe-$kind.log" -Tail 9
 $resolved=(Resolve-Path -LiteralPath $dir).Path
 if((Split-Path $resolved -Parent) -ne (Resolve-Path build).Path -or (Split-Path $resolved -Leaf) -notmatch '^probe-[a-f0-9]{32}$'){throw 'unexpected probe directory'}
 Remove-Item -LiteralPath $resolved -Recurse -Force
}
