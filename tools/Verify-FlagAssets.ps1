$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$ui=Join-Path $PSScriptRoot '../UI'
$codes=Get-Content (Join-Path $ui 'Countries.txt') -Encoding utf8 | ForEach-Object {($_ -split '\|')[0]}
$zip=[IO.Compression.ZipFile]::OpenRead((Join-Path $ui 'Flags.zip'))
try {
    foreach($code in $codes){
        $image=$zip.GetEntry($code.ToLowerInvariant()+'.png')
        if(!$image -or !$image.Length){throw "Missing flag for $code"}
    }
    "Verified $($codes.Count) country codes in Flags.zip"
} finally {$zip.Dispose()}
