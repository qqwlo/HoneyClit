param([string]$Archive)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=Split-Path -Parent $PSScriptRoot
$version='16.0.4'
$name="tor-expert-bundle-windows-x86_64-$version.tar.gz"
# https://dist.torproject.org/torbrowser/16.0.4/sha256sums-signed-build.txt
$sha='a604c095282582fb7a466a47c945715f0ea148cbe8bbfe71a070970c702dbbd9'
$dir=Join-Path $root 'build/TorExpert'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$cache=Join-Path $dir $name
if(!$Archive){$Archive=$cache}
elseif(!(Test-Path -LiteralPath $Archive -PathType Leaf)){throw 'Tor Expert Bundle archive does not exist'}
if(!(Test-Path -LiteralPath $Archive)){
    foreach($base in "https://dist.torproject.org/torbrowser/$version","https://archive.torproject.org/tor-package-archive/torbrowser/$version","https://downloads.sourceforge.net/project/tor-browser.mirror/$version"){
        try {
            Invoke-WebRequest "$base/$name" -OutFile "$Archive.part" -TimeoutSec 120
            if((Get-FileHash -LiteralPath "$Archive.part").Hash -eq $sha){
                Move-Item -LiteralPath "$Archive.part" -Destination $Archive
                break
            }
        }catch{Write-Verbose "Could not download from $base"}
    }
}
if(!(Test-Path -LiteralPath $Archive) -or (Get-FileHash -LiteralPath $Archive).Hash -ne $sha){throw "Missing or invalid Tor Expert Bundle $version. See BUILD.md."}
$archivePath=(Resolve-Path -LiteralPath $Archive).Path
if($archivePath -ne $cache){Copy-Item -LiteralPath $archivePath -Destination $cache -Force}
$zip=Join-Path $dir "TorExpert-$version.zip"
$expected=@{
    'tor.exe'='67A4E82AF0FF88E04D0CDA06D185CE9F140001F182D485295F6E0442925ABF43'
    'lyrebird.exe'='A4DB7E0D98079297231B804DEE9F530FACE815BC1127B19636A158EEF77A417C'
    'pt_config.json'='3F11D303C30191B3B1D382B9BADD882D87FD87550D061F7D25A1B31226FC9B75'
    'licenses/tor.txt'='5DC29EA302CC75DB6DB4A7C88D7B5D4638B4E0F5F1D2E6D21CE71F707470B766'
    'licenses/lyrebird.txt'='93CC0AFFDFFDAED8ABCA7E19B74FE31C3268D8117DDC45506872A300F77D166B'
    'licenses/libevent.txt'='FF02EFFC9B331EDCDAC387D198691BFA3E575E7D244AD10CB826AA51EF085670'
    'licenses/openssl.txt'='7D5450CB2D142651B8AFA315B5F238EFC805DAD827D91BA367D8516BC9D49E7A'
    'licenses/zlib.txt'='E32FF4E00D9D94930537635291DA39E7E612703334BF6FDE8C7F1686FE8A45A2'
}
function Test-TorResource([string]$path){
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){return $false}
    try{
        $resource=[IO.Compression.ZipFile]::OpenRead($path)
        try{
            if($resource.Entries.Count -ne $expected.Count){return $false}
            foreach($key in $expected.Keys){
                $item=$resource.GetEntry($key)
                if(!$item -or $item.Length -gt 32MB){return $false}
                $stream=$item.Open()
                try{if((Get-FileHash -InputStream $stream).Hash -ne $expected[$key]){return $false}}
                finally{$stream.Dispose()}
            }
            return $true
        }finally{$resource.Dispose()}
    }catch{return $false}
}
if(Test-TorResource $zip){return}
$entries=[ordered]@{
    'tor/tor.exe'='tor.exe'
    'tor/pluggable_transports/lyrebird.exe'='lyrebird.exe'
    'tor/pluggable_transports/pt_config.json'='pt_config.json'
    'docs/tor.txt'='licenses/tor.txt'
    'docs/lyrebird.txt'='licenses/lyrebird.txt'
    'docs/libevent.txt'='licenses/libevent.txt'
    'docs/openssl.txt'='licenses/openssl.txt'
    'docs/zlib.txt'='licenses/zlib.txt'
}
$paths=@($entries.Keys)
& tar.exe -xzf $archivePath -C $dir @paths
if($LASTEXITCODE){throw 'Tor Expert Bundle extraction failed'}
$outFile=Join-Path $dir ([guid]::NewGuid().ToString('N')+'.zip')
$output=[IO.Compression.ZipFile]::Open($outFile,[IO.Compression.ZipArchiveMode]::Create)
try{
    foreach($key in $paths){
        $entry=$output.CreateEntry($entries[$key],[IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
        $read=[IO.File]::OpenRead((Join-Path $dir $key))
        try{$write=$entry.Open();try{$read.CopyTo($write)}finally{$write.Dispose()}}finally{$read.Dispose()}
    }
}finally{$output.Dispose()}
if(!(Test-TorResource $outFile)){throw 'Tor resource integrity check failed'}
Move-Item -LiteralPath $outFile -Destination $zip -Force
