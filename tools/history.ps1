param([string]$Version)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$history=Get-Content "$root/history.json" -Raw -Encoding utf8 | ConvertFrom-Json
if(!$Version){$Version=$history[0].version}
$utf8=New-Object System.Text.UTF8Encoding($false)
$seen=@{}
$all=foreach($v in $history){
 if($seen.ContainsKey($v.version) -or $v.version -notmatch '^[0-9.]+(-beta(\.\d+)?)?$' -or !$v.ru -or !$v.en){throw 'Invalid history entry'}
 $seen[$v.version]=1
 $date=if($v.date){[DateTime]::ParseExact($v.date,'yyyy-MM-dd',[cultureinfo]::InvariantCulture).ToString('dd.MM.yyyy')}else{'Не опубликовано / Unreleased'}
 $body=@("**v$($v.version) — $date**",'','### Русский','')+@($v.ru|ForEach-Object {"- $_"})+@('','### English','')+@($v.en|ForEach-Object {"- $_"})
 if($v.version -eq $Version){$selected=$body}
 $body
 ''
}
if(!$selected){throw 'Unknown version'}
[IO.Directory]::CreateDirectory("$root/build")|Out-Null
[IO.File]::WriteAllLines("$root/CHANGELOG.md",[string[]]$all[0..($all.Length-2)],$utf8)
[IO.File]::WriteAllLines("$root/build/release-notes.md",[string[]]$selected[2..($selected.Length-1)],$utf8)
