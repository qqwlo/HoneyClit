$ErrorActionPreference='Stop'
Push-Location "$PSScriptRoot\.."
$online=$env:HONEY_TEST_ONLINE
$gallery=$env:HONEY_GALLERY
$tor=$env:HONEY_TOR_LIVE
try {
    $env:HONEY_TEST_ONLINE='0'
    $env:HONEY_GALLERY='0'
    $env:HONEY_TOR_LIVE='0'
    New-Item -ItemType Directory -Force build | Out-Null
    foreach($test in 'ImportTest','FeedHttp','FeedPerf','Subscription','ServerListTest','CounterPerf','PanelPerf','IdlePerf','Startup','Smoke','Crash','GuardTest','SmartTest','RecoveryTest','FlowTest','ChildRules','HistoryTest','FlagTest','Panels','UI','TorTest','TorSocksTest','TorSystemTest','TorFence','TorUI'){
        $log="build/$test-regression.log"
        $compiled="build/$test-regression-build.log"
        try {
            & ./build.ps1 -Test $test *> $compiled
            if($LASTEXITCODE){throw "Compilation failed, see $compiled"}
            $exe="./dist/$test.exe"
            if($test -eq 'Subscription'){
                $id=[guid]::NewGuid().ToString()
                & $exe $id initial *> $log
                if(!$LASTEXITCODE){& $exe $id reload *>> $log}
            }else{
                & $exe *> $log
            }
            if($LASTEXITCODE){throw "Test failed, see $log"}
            Write-Output "$test OK"
        }catch{
            Write-Output "Failed $test"
            throw
        }
    }
}finally{
    $env:HONEY_TEST_ONLINE=$online
    $env:HONEY_GALLERY=$gallery
    $env:HONEY_TOR_LIVE=$tor
    Pop-Location
}
