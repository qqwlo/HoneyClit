# Windows x64, Go 1.27.5. Run in an extracted copy of NativeWarp-Source.zip.
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:CGO_ENABLED='0'
$env:GOWORK='off'
go mod download
if($LASTEXITCODE){throw 'Module download failed'}
go mod verify
if($LASTEXITCODE){throw 'Module verification failed'}
go test -mod=readonly -count=1 -p 4 -timeout 50s .
if($LASTEXITCODE){throw 'Tests failed'}
go build -mod=readonly -p 4 -trimpath -buildvcs=false -ldflags '-s -w' -o HoneyWarp.exe .
if($LASTEXITCODE){throw 'Build failed'}
Get-FileHash HoneyWarp.exe
