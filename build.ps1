param([string]$Test = '', [switch]$Package, [switch]$Dev, [ValidateSet("dev","minimal","warp","warp2","warp3","smooth","silk","neutral","installer","portable")][string]$DevFolder = "dev")
$ErrorActionPreference='Stop'
if (($Dev -and $Package) -or ($Test -and ($Dev -or $Package))) {throw 'Choose exactly one build target'}
Set-Location $PSScriptRoot
if($Package){ & ./packaging/release.ps1; return }
New-Item -ItemType Directory dist,build -Force | Out-Null
Copy-Item Vendor/GPL-3.0.txt dist -Force
if(!(Test-Path Vendor/HoneyWarp.exe)){
    Push-Location
    try { & ./NativeWarp/build.ps1 } finally { Pop-Location }
}
if (!(Test-Path dist/sing-box.exe)) {
    Invoke-WebRequest https://github.com/SagerNet/sing-box/releases/download/v1.14.10/sing-box-1.14.10-windows-amd64.zip -OutFile build/core.zip
    if ((Get-FileHash build/core.zip).Hash -ne 'd7511909646e200c4e37ca518755d9c111d890eb41db7314e88c92c5f8005a77') {throw 'Core hash mismatch'}
    Expand-Archive build/core.zip build/core -Force
    Get-ChildItem build/core/*/* | Copy-Item -Destination dist -Force
}
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if((Get-FileHash Vendor/Flowseal-2.0.0.zip).Hash -ne 'd684dd566ff286a4c4fc5615e06455058859f01e98142e2853468a9509ac3d70'){throw 'Invalid Flowseal bundle'}
$iconSource = (Get-Item 'tools/Icon.cs','UI/Honey-Clit-Earth.svg' | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 1).LastWriteTimeUtc
if (!(Test-Path 'Honey.ico') -or !(Test-Path 'UI/Honey.Light.ico') -or
    (Get-Item 'Honey.ico').LastWriteTimeUtc -lt $iconSource -or (Get-Item 'UI/Honey.Light.ico').LastWriteTimeUtc -lt $iconSource) {
    & "$framework\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 "/lib:$framework\WPF" /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xml.Linq.dll /r:System.Xaml.dll /out:build\Brand.exe tools\Icon.cs *> build\brand.log
    if ($LASTEXITCODE) { Get-Content build\brand.log -First 8; throw 'Icon compiler failed' }
    & .\build\Brand.exe *>> build\brand.log
    if ($LASTEXITCODE) { Get-Content build\brand.log -First 8; throw 'Icon conversion failed' }
}
$flags = @('/resource:Vendor\Flowseal-2.0.0.zip,Flow.zip','/resource:Vendor\LICENSE-Flowseal.txt,FlowLicense.txt','/nologo','/platform:x64','/optimize+','/codepage:65001','/win32manifest:app.manifest','/win32icon:Honey.ico',
    "/lib:$framework\WPF",'/r:PresentationCore.dll','/r:PresentationFramework.dll','/r:WindowsBase.dll','/r:System.Xaml.dll',
    '/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.ServiceProcess.dll','/r:System.Net.Http.dll','/r:System.Runtime.Serialization.dll',
    '/resource:UI\Theme.xaml,Theme.xaml','/resource:UI\Strings.txt,Strings.txt','/resource:Honey.ico,Honey.ico','/resource:UI\Honey.Light.ico,Honey.Light.ico','/r:System.IO.Compression.dll','/resource:UI\Countries.txt,Countries.txt','/resource:UI\Flags.zip,Flags.zip')
$flags += @('/resource:packaging\update.pub,UpdateKey','/resource:history.json,history.json')
& ./tools/tor-bundle.ps1
$flags += '/resource:build\TorExpert\TorExpert-16.0.4.zip,TorExpert.zip'
# Package only the two artwork regions from the supplied UI sheet.
Add-Type -AssemblyName System.Drawing
$sheet=[Drawing.Bitmap]::new((Resolve-Path UI/RussiaTemplate.png).Path)
try {
    foreach($theme in 'Light','Dark'){
        $y=if($theme -eq 'Light'){187}else{917}
        $region=[Drawing.Rectangle]::new(527,$y,193,172)
        $sprite=$sheet.Clone($region,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $name="Russia.$theme.png"
        try {$sprite.Save((Join-Path $PSScriptRoot "build\$name"),[Drawing.Imaging.ImageFormat]::Png)}
        finally {$sprite.Dispose()}
        $flags+="/resource:build\$name,$name"
    }
} finally {$sheet.Dispose()}
$sources = @(Get-ChildItem *.cs,UI\*.cs,Views\*.cs -File | ForEach-Object { $_.FullName })
if ($Test) {
    if ($Test -notmatch '^\w+$') { throw 'Invalid test name' }
    $flags += @('/target:exe',"/main:$Test","/out:dist\$Test.exe",'/define:TEST')
    $sources += "tests\$Test.cs"
} elseif ($Dev) {
    if($DevFolder -eq 'portable'){$flags += '/define:PORTABLE'}
    $devPath = Join-Path build $DevFolder
    New-Item -ItemType Directory -Force $devPath | Out-Null
    Copy-Item dist/sing-box.exe,dist/libcronet.dll,dist/LICENSE,dist/GPL-3.0.txt,Vendor/LICENSE-Flowseal.txt,README.md $devPath -Force
    $flags += @('/target:winexe',"/out:$devPath\Honey Clit.exe")
} else {
    $flags += @('/target:winexe','/out:dist\Honey Clit.exe')
}
$warpDir = if($Dev){$devPath}else{'dist'}
$warpTarget = Join-Path $warpDir 'HoneyWarp.exe'
if (!(Test-Path -LiteralPath $warpTarget) -or (Get-FileHash $warpTarget).Hash -ne (Get-FileHash Vendor/HoneyWarp.exe).Hash) {
    Copy-Item Vendor/HoneyWarp.exe $warpDir -Force
}
Copy-Item Vendor/LICENSE-Warp.txt $warpDir -Force
& "$framework\csc.exe" @flags @sources *> build\compile.log
if ($LASTEXITCODE) { Get-Content build\compile.log -First 14; throw 'Compilation failed' }
if ((Get-Item build\compile.log).Length) { Get-Content build\compile.log -First 12 }
