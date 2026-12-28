$ErrorActionPreference='Stop'
$f=(Resolve-Path release/*.exe).Path
$asm=[Reflection.Assembly]::LoadFile($f)
function Assert-Ok($ok,$what){
    if(!$ok){throw $what}
    "PASS $what"
}
$raw=[IO.File]::ReadAllBytes($f)
$pe=[BitConverter]::ToInt32($raw,60)
Assert-Ok ([BitConverter]::ToUInt16($raw,$pe+92) -eq 2) 'Windows GUI subsystem'
Assert-Ok (!(($asm.GetReferencedAssemblies().Name -join ',') -match 'PowerShell|Automation')) 'no PowerShell runtime'
$t=[Ticket]::new()
$t.Host='DESKTOP-11'
$t.User='nd1234abcd'
foreach($item in '商品 素材','📂','share_@.test','平面设计','abc',('长'*80)){
    $t.Share=$item
    $r=[Ticket]::Parse("  "+$t.Encode()+"  ")
    Assert-Ok ($r.Share -eq $t.Share -and $r.Host -eq $t.Host -and $r.User -ceq $t.User) 'roundtrip'
}
$plain=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($t.Encode().Substring(4)))
Assert-Ok ($plain -ceq "$($t.Host)|$($t.Share)|$($t.User)") 'only host share user'
foreach($u in 'shareuser','abc-02','办公室'){Assert-Ok ([Engine]::ValidName($u)) 'username'}
foreach($u in '','abc\xyz','..','pc/name'){Assert-Ok (![Engine]::ValidName($u)) 'invalid username'}
foreach($d in 'd:\Photos','D:\photos\','D:\photos\A','D:\'){Assert-Ok ([Engine]::Overlap('D:\Photos',$d)) 'overlap'}
foreach($d in 'D:\Photos2','D:\Photo','C:\Photos'){Assert-Ok (![Engine]::Overlap('D:\Photos',$d)) 'separate folder'}
foreach($item in '', 'bad', 'ND4-aaaaaaa',($t.Encode().Substring(0,24))){
    $rejected=$false
    try{[Ticket]::Parse($item)}catch{$rejected=$true}
    Assert-Ok $rejected 'reject invalid code'
}
Assert-Ok ([Ticket]::Free([string[]]@('Z:','y:')) -eq 'X:') 'skip drives'
Assert-Ok (![Ticket]::Free([string[]]@(68..90|%{([char]$_).ToString()+':'}))) 'all drives busy'
$stream=[io.file]::OpenRead($f)
$reader=[System.Reflection.PortableExecutable.PEReader]::new($stream)
Assert-Ok ($reader.PEHeaders.CorHeader.EntryPointTokenOrRelativeVirtualAddress -gt 0) 'managed entry point'
$reader.Dispose();$stream.Dispose()
$source=Get-Content -Raw Engine.cs
$pub=$source.Substring($source.IndexOf('public static string Publish(')).Split('public static void Stop(')[0]
$stop=$source.Substring($source.IndexOf('public static void Stop(')).Split('public static string Remote(')[0]
Assert-Ok ($pub.IndexOf('Authenticate(r,') -gt 0 -and $pub.IndexOf('Authenticate(r,') -lt $pub.IndexOf('Firewall(id,true)')) 'verify before share changes'
Assert-Ok ($pub.IndexOf('CheckExisting(path)') -gt 0 -and $pub.IndexOf('CheckExisting(path)') -lt $pub.IndexOf('AddShare(t,')) 'check existing shares first'
Assert-Ok ($pub -notmatch 'NetUserAdd|NetUserDel') 'publish reuses account'
Assert-Ok ($stop -notmatch 'NetUserDel|NetUserAdd') 'stop leaves account'
Assert-Ok ((Get-Content -Raw *.cs | Out-String) -notmatch 'NetUserSetInfo|NetUserChangePassword') 'no password setter'
Assert-Ok ($source -match 'persist\?1:0' -and $source -match 'Remember\(t,password\)') 'persistent mapping and credential handling'
function Rejected($block){try{& $block|Out-Null;return $false}catch{return $true}}
foreach($bad in 'bad$','name.','a|b','x\y','..','',('长'*81)){Assert-Ok (Rejected {[Ticket]::CheckName($bad)}) 'invalid share rejected'}
Assert-Ok ([Ticket]::Parse('\\PC-A\资料 2026').Share -eq '资料 2026') 'paste UNC'
Assert-Ok ([Ticket]::FromPath('\\192.168.2.10\文档','同事').Host -eq '192.168.2.10') 'IPv4 UNC'
Assert-Ok ([Ticket]::Parse($t.Encode().Replace('ND6-','ND5-')).User -eq $t.User) 'legacy v5 link'
Assert-Ok (Rejected {[Engine]::AccountDecision(0,$true)}) 'existing user never recreated'
Assert-Ok (Rejected {[Engine]::AccountDecision(2221,$false)}) 'new user only if explicit'
Assert-Ok (!(Rejected {[Engine]::AccountDecision(0,$false)})) 'existing user reuses'
Assert-Ok (!(Rejected {[Engine]::AccountDecision(2221,$true)})) 'new user explicit'
Assert-Ok (Rejected {[Engine]::AccountDecision(5,$true)}) 'stop if user lookup denied'
$r=[Request]::new();$r.op='publish';$r.folder='D:\资料';$r.user='中文名';$r.password='! a = b +';$r.sync=$true
$m=[io.memorystream]::new()
$r.Send([io.binarywriter]::new($m));$m.Position=0
$d=[Request]::Read([io.binaryreader]::new($m))
Assert-Ok ($d.password -ceq $r.password -and $d.sync -and !$d.create -and $d.user -ceq $r.user) 'request stream roundtrip'
$m.Dispose()
Assert-Ok ([Engine]::CanRestore('1','2','2')) 'revert only matching grant'
Assert-Ok (![Engine]::CanRestore('1','2','1')) 'already restored noop'
Assert-Ok (Rejected {[Engine]::CanRestore('1','2','3')}) 'preserve external permission edits'
Assert-Ok ([Engine]::CanRestore('','2','2')) 'new grant reversible'
Assert-Ok (Rejected {[Engine]::CanRestore('','','4')}) 'no removal without snapshot'

$item=[Item]::new()
$item.key='Y:';$item.path='\\OFFICE-PC\Shared';$item.mode='是';$item.own=$true
Assert-Ok ([Engine]::RetryCandidate($item)) 'persistent own eligible'
$item.own=$false
Assert-Ok (![Engine]::RetryCandidate($item)) 'skip external'
$item.own=$true;$item.mode='否'
Assert-Ok (![Engine]::RetryCandidate($item)) 'skip temporary'
$item.mode='是';$item.path='D:\Local'
Assert-Ok (![Engine]::RetryCandidate($item)) 'skip local'
Assert-Ok ([Engine]::CredentialsFailed(1326) -and [Engine]::CredentialsFailed(1219) -and [Engine]::CredentialsFailed(5)) 'stop on auth failure'
Assert-Ok (![Engine]::CredentialsFailed(53)) 'allow network recovery'
$judge=$asm.GetType('Bridge').GetMethod('DesktopProblem')
function Test-SessionMatch([long]$a,[long]$b){$judge.Invoke($null,[object[]]@($a,$b))}
Assert-Ok ((Test-SessionMatch 77 77) -eq '') 'admin shares desktop logon'
Assert-Ok ((Test-SessionMatch 77 78) -ne '') 'separate UAC logons blocked'
Assert-Ok ((Test-SessionMatch 0 0) -ne '') 'unavailable desktop not accepted'
Assert-Ok ((Test-SessionMatch 77 0) -ne '') 'shell startup pending'
Assert-Ok ((Test-SessionMatch 4294967300 4) -ne '') 'full logon identifier compared'
Assert-Ok ((Get-Content -Raw Window.cs) -notmatch 'if\(Bridge.Admin\(\)\)throw') 'no blanket admin block'

Assert-Ok ($asm.GetName().Version.ToString(3) -eq '1.0.3') 'assembly ID'
Assert-Ok ([Diagnostics.FileVersionInfo]::GetVersionInfo($f).ProductVersion -eq '1.0.3') 'product ID'
Assert-Ok ($asm.GetManifestResourceNames() -contains 'FolderShare.png') 'embedded branding'
$t=[Ticket]::FromPath('\\Test-pc\文件','Tester')
$demo='x|&中文 !'
$data=$t.Bundle($demo,'192.168.30.6')
$round=[Ticket]::Parse($data)
Assert-Ok ($round.Secret -ceq $demo -and $round.Path -ceq $t.Path -and $round.User -ceq $t.User) 'password code unicode roundtrip'
Assert-Ok ($round.Alternate -ceq '192.168.30.6') 'alternate address'
Assert-Ok ([Ticket]::Parse($t.Encode()).Secret -ceq '') 'legacy code no password'
Assert-Ok ([Ticket]::Parse($t.Bundle('','10.2.3.5')).Secret -ceq '') 'opt-out keeps password empty'
Assert-Ok (Rejected {[Ticket]::Parse($t.Bundle('test','8.8.8.8'))}) 'external alternate rejected'
Assert-Ok (Rejected {[Ticket]::Parse('FS1-!!!')}) 'malformed payload'
Assert-Ok (Rejected {[Ticket]::Parse($t.Bundle(('a'*257),''))}) 'length cap'
Assert-Ok (Rejected {[Ticket]::Parse($t.Bundle("abc`0xyz",''))}) 'no null in password'
Assert-Ok ((Get-Content -Raw Update.cs) -match 'stable.txt') 'separate update feed'
Assert-Ok ((Get-Content -Raw Profiles.cs) -match 'p.category==2') 'domain guard present'
