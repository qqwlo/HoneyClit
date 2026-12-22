$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$env:PATH="$PSScriptRoot\..\build\go\bin;"+$env:PATH
$env:GOPATH=(Resolve-Path ..\build).Path+'\go-work'
$env:GOCACHE=(Resolve-Path ..\build).Path+'\go-cache'
$env:CGO_ENABLED='0'
go mod download
if($LASTEXITCODE){throw 'Dependency download failed'}
go mod verify
if($LASTEXITCODE){throw 'Dependency verification failed'}
go test -count=1 -p 4 -v -timeout 50s .
if($LASTEXITCODE){throw 'Native transport tests failed'}
go build -p 4 -trimpath -buildvcs=false -ldflags '-s -w' -o ../build/HoneyWarp.exe .
if($LASTEXITCODE){throw 'Transport build failed'}
$licenses="HoneyWarp - GPL-3.0. Source: NativeWarp. Dependencies follow.`r`n"
$licenses+=[IO.File]::ReadAllText((Join-Path (go env GOROOT) 'LICENSE'))
foreach($line in (go list -deps -f '{{with .Module}}{{.Path}}@{{.Version}}{{end}}' .|Sort-Object -Unique)){
 if($line -like '*@v*'){
  $licenses+="`r`n$line`r`n"+[IO.File]::ReadAllText("$env:GOPATH/pkg/mod/$line/LICENSE")
 }
}
[IO.File]::WriteAllText((Resolve-Path ../Vendor).Path+'\LICENSE-Warp.txt',$licenses)
Copy-Item ../build/HoneyWarp.exe ../Vendor/HoneyWarp.exe -Force
Get-FileHash ../Vendor/HoneyWarp.exe
