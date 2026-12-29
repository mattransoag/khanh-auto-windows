# Embedded PRO 5.0 technician backend. No arbitrary script or disk-number input.
# Operations on a VHDX created by this application in this session only.
param([ValidateSet('SelfTest','Create','Inspect','IdentifyData','Partition','Format','Resize','Merge','Delete','Capture','Apply','Boot','Clone','Detach','Setup')][string]$Operation='SelfTest')
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.Encoding]::UTF8

function Assert([bool]$Condition,[string]$Message){if(!$Condition){throw $Message}}
function ValidHash([string]$Hash){return $Hash -cmatch '^[A-Fa-f0-9]{64}$'}
function NeedAdmin {
  $p = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
  Assert ($p.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) 'Administrator required.'
}
function LocalPath([string]$Raw,[string]$Ext) {
  Assert (!([string]::IsNullOrWhiteSpace($Raw))) 'Path required.'
  $p=[IO.Path]::GetFullPath($Raw)
  Assert ($p -match '^[A-Za-z]:\\[^:*?"<>|]+$') 'Local path required, no ADS or UNC.'
  if($Ext){Assert ([IO.Path]::GetExtension($p) -ieq $Ext) 'Unexpected extension.'}
  $root=[IO.Path]::GetPathRoot($p)
  $drive=[IO.DriveInfo]::new($root)
  Assert ($drive.DriveType -in @([IO.DriveType]::Fixed,[IO.DriveType]::Removable)) 'Local fixed/removable disk required.'
  $item=Get-Item -LiteralPath $p -ErrorAction SilentlyContinue
  if(!$item){$item=Get-Item -LiteralPath ([IO.Path]::GetDirectoryName($p))}
  while($item) {
    Assert (!(($item.Attributes -band [IO.FileAttributes]::ReparsePoint))) 'Junction/symlink blocked.'
    if($item -is [IO.FileInfo]){$item=$item.Directory}else{$item=$item.Parent}
  }
  return $p
}
function Get-SessionRoot {
  $r=LocalPath $env:KAW5_SESSION ''
  Assert ([IO.Path]::GetFileName($r) -cmatch '^KAW5-LAB-[a-f0-9]{32}$') 'Invalid lab session.'
  Assert ((Test-Path -LiteralPath $r -PathType Container)) 'Missing lab directory.'
  return $r
}
function LabPath { LocalPath (Join-Path (Get-SessionRoot) 'lab.vhdx') '.vhdx' }
function Read-LabDisk {
  $path=LabPath
  Assert (Test-Path -LiteralPath $path -PathType Leaf) 'No session VHDX.'
  $image=Get-DiskImage -ImagePath $path
  Assert ($image.Attached -eq $true) 'Lab disk is not mounted.'
  $ds=@($image | Get-Disk)
  Assert ($ds.Count -eq 1) 'Ambiguous virtual disk mapping.'
  $d=$ds[0]
  Assert ([string]$d.BusType -in @('File Backed Virtual','Virtual')) 'Not a verified virtual disk.'
  Assert (!$d.IsBoot -and !$d.IsSystem -and !$d.IsOffline -and !$d.IsReadOnly) 'Protected disk.'
  Assert ($d.Size -ge 4GB -and $d.Size -le 128GB) 'Outside lab capacity.'
  # Never accept disk numbers or identities from the user.
  return $d
}
function Read-DataPart([int]$N) {
  Assert ($N -gt 0 -and $N -le 128) 'Invalid partition.'
  $d=Read-LabDisk
  $p=Get-Partition -DiskNumber $d.Number -PartitionNumber $N
  Assert ($p.DiskNumber -eq $d.Number -and !$p.IsBoot -and !$p.IsSystem -and !$p.IsReadOnly -and !$p.IsHidden) 'Protected partition.'
  # Only basic-data GPT or IFS MBR partitions may be modified.
  Assert (($d.PartitionStyle -eq 'GPT' -and ([string]$p.GptType).Trim('{}') -ieq 'ebd0a0a2-b9e5-4433-87c0-68b6b72699c7') -or ($d.PartitionStyle -eq 'MBR' -and [int]$p.MbrType -eq 7)) 'Only basic data partitions.'
  return $p
}
function Get-PartLetter($p) {
  Assert ([string]$p.DriveLetter -cmatch '^[A-Z]$') 'Partition needs assigned drive letter.'
  $again=Get-Partition -DriveLetter $p.DriveLetter
  $d=Read-LabDisk
  Assert ($again.DiskNumber -eq $d.Number -and $again.PartitionNumber -eq $p.PartitionNumber -and $again.Offset -eq $p.Offset) 'Drive identity changed.'
  return "$($p.DriveLetter):\"
}
function Number([string]$Raw,[int]$Lo,[int]$Hi) {
  $n=0
  Assert ([int]::TryParse($Raw,[ref]$n) -and $n -ge $Lo -and $n -le $Hi) 'Invalid numeric value.'
  return $n
}
function Native([string]$Exe,[string[]]$Arguments) {
  & (Join-Path $env:SystemRoot "System32\$Exe") @Arguments
  Assert ($LASTEXITCODE -eq 0) "$Exe failed with exit code $LASTEXITCODE."
}
function Report {
  $d=Read-LabDisk
  $d | Select-Object Number,PartitionStyle,Size,AllocatedSize,BusType,IsBoot,IsSystem | Format-List | Out-String
  Get-Partition -DiskNumber $d.Number | Select-Object PartitionNumber,DriveLetter,Type,Offset,Size,IsHidden | Format-Table -AutoSize | Out-String
}
function ImageFile([string]$Raw) {
  Assert ([IO.Path]::GetExtension($Raw) -iin @('.wim','.esd')) 'WIM or ESD required.'
  $p=LocalPath $Raw ([IO.Path]::GetExtension($Raw))
  Assert (Test-Path -LiteralPath $p -PathType Leaf) 'Missing image.'
  Assert (ValidHash $env:KAW5_HASH) 'Expected SHA-256 required.'
  Assert ((Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash -ieq $env:KAW5_HASH) 'Image SHA-256 mismatch.'
  return $p
}
function Confirm-Op { Assert ($env:KAW5_CONFIRM -ceq "LAB-$Operation") 'Explicit action-specific confirmation required.' }

if($Operation -eq 'SelfTest'){
  Assert (ValidHash ('A'*64)) 'Hash validation failed.'
  Assert (!(ValidHash 'not-an-iso')) 'Invalid hash accepted.'
  Assert ((Number '32' 1 128) -eq 32) 'Bounds failed.'
  $blocked=$false;try{Number '129' 1 128}catch{$blocked=$true};Assert $blocked 'Invalid bound accepted.'
  'PASS: pure fixture validation. No disk or Setup commands run.';return
}

NeedAdmin
switch($Operation){
  'Setup' {
    Assert ($env:KAW5_CONFIRM -ceq 'START-INTERACTIVE-SETUP') 'Explicit Setup confirmation required.'
    $iso=LocalPath $env:KAW5_IMAGE '.iso'
    Assert (Test-Path -LiteralPath $iso -PathType Leaf) 'ISO required.'
    Assert (ValidHash $env:KAW5_HASH) 'SHA-256 from Microsoft required.'
    Assert ((Get-FileHash -LiteralPath $iso -Algorithm SHA256).Hash -ieq $env:KAW5_HASH) 'ISO SHA-256 mismatch.'
    $existing=Get-DiskImage -ImagePath $iso
    Assert (!$existing.Attached) 'ISO already mounted; close/unmount it first.'
    $mounted=$false;$launched=$false
    try{
      $im=Mount-DiskImage -ImagePath $iso -StorageType ISO -Access ReadOnly -PassThru
      $mounted=$true
      $vols=@($im | Get-Volume | Where-Object {$_.DriveLetter})
      Assert ($vols.Count -eq 1) 'Ambiguous ISO volume.'
      $file=Join-Path "$($vols[0].DriveLetter):\" 'setup.exe'
      Assert (Test-Path -LiteralPath $file -PathType Leaf) 'Missing setup.exe.'
      $sig=Get-AuthenticodeSignature -LiteralPath $file
      Assert ($sig.Status -eq 'Valid' -and $sig.SignerCertificate -and $sig.SignerCertificate.Subject -match '(?:^|,\s*)O=Microsoft Corporation(?:,|$)') 'Microsoft signature check failed.'
      Assert ((Get-FileHash -LiteralPath $iso -Algorithm SHA256).Hash -ieq $env:KAW5_HASH) 'ISO changed.'
      # Interactive vendor Setup only: no /quiet, /auto, /eula accept or boot writes.
      Start-Process -FilePath $file -WorkingDirectory ([IO.Path]::GetDirectoryName($file)) -ErrorAction Stop
      $launched=$true
      'Setup launched interactively. ISO remains mounted; operator owns all Setup choices.'
    }finally{if($mounted -and !$launched){Dismount-DiskImage -ImagePath $iso -ErrorAction SilentlyContinue}}
    return
  }
  'Create' {
    Confirm-Op
    $r=Get-SessionRoot;$vhd=LabPath
    Assert (!(Test-Path -LiteralPath $vhd)) 'Lab VHD already exists.'
    $capacity=Number $env:KAW5_SIZE 4 128
    $hostDrive=[IO.DriveInfo]::new([IO.Path]::GetPathRoot($r))
    Assert ($hostDrive.AvailableFreeSpace -ge ([int64]$capacity*1GB+512MB)) 'Insufficient host space for full LAB capacity.'
    Assert ($env:KAW5_STYLE -cin @('GPT','MBR')) 'Bad partition style.'
    # DiskPart script can only CREATE a new VHDX file; no disk select/clean/format.
    Assert ($vhd -notmatch '["\r\n]') 'Unsafe path.'
    $script=Join-Path $r ('create-'+[Guid]::NewGuid().ToString('N')+'.txt')
    [IO.File]::WriteAllText($script,('create vdisk file="{0}" maximum={1} type=expandable' -f $vhd,($capacity*1024)) + [Environment]::NewLine,[Text.Encoding]::Unicode)
    try{Native 'diskpart.exe' @('/s',$script)}finally{Remove-Item -LiteralPath $script -ErrorAction SilentlyContinue}
    Assert (Test-Path -LiteralPath $vhd -PathType Leaf) 'DiskPart did not create VHD.'
    try{
      Mount-DiskImage -ImagePath $vhd -StorageType VHDX -Access ReadWrite | Out-Null
      $d=Read-LabDisk
      Assert ($d.PartitionStyle -eq 'RAW') 'VHD not new/RAW.'
      Initialize-Disk -InputObject $d -PartitionStyle $env:KAW5_STYLE | Out-Null
      Report
    }catch{Dismount-DiskImage -ImagePath $vhd -ErrorAction SilentlyContinue;throw}
  }
  'Inspect' {Report}
  'IdentifyData' {
    Assert ($env:GITHUB_ACTIONS -eq 'true' -and $env:RUNNER_ENVIRONMENT -eq 'github-hosted') 'Hosted runner only.'
    $d=Read-LabDisk
    $data=@(Get-Partition -DiskNumber $d.Number | ForEach-Object {try{Read-DataPart $_.PartitionNumber}catch{}})
    Assert ($data.Count -eq 1) 'Expected exactly one data partition, not guessing.'
    "KAW5_PARTITION=$($data[0].PartitionNumber)"
  }
  'Partition' {
    Confirm-Op;$d=Read-LabDisk;$gb=Number $env:KAW5_SIZE 1 120
    # Use CIM object from exact VHD path; not user-supplied disk number.
    $p=New-Partition -InputObject $d -Size ([uint64]$gb*1GB) -AssignDriveLetter
    $p|Format-Table PartitionNumber,DriveLetter,Type,Size;Report
  }
  'Format' {
    Confirm-Op;$n=Number $env:KAW5_PART 1 128
    $p=Read-DataPart $n
    Assert ($env:KAW5_FS -cin @('NTFS','FAT32','exFAT')) 'Invalid filesystem.'
    if($env:KAW5_FS -eq 'FAT32'){Assert ($p.Size -le 32GB) 'Conservative FAT32 lab cap 32 GiB.'}
    $null=Get-PartLetter $p
    Format-Volume -Partition $p -FileSystem $env:KAW5_FS -NewFileSystemLabel 'KAW5-LAB' -Confirm:$false
    Report
  }
  'Resize' {
    Confirm-Op;$p=Read-DataPart (Number $env:KAW5_PART 1 128)
    $v=$p|Get-Volume;Assert ($v.FileSystem -eq 'NTFS') 'Resize only supported NTFS lab volumes.'
    $sz=[uint64](Number $env:KAW5_SIZE 1 120)*1GB
    $lim=Get-PartitionSupportedSize -InputObject $p
    Assert ($sz -ge $lim.SizeMin -and $sz -le $lim.SizeMax) 'Outside supported resize limits.'
    Resize-Partition -InputObject $p -Size $sz;Report
  }
  'Merge' {
    Confirm-Op
    $a=Read-DataPart (Number $env:KAW5_PART 1 128)
    $d=Read-LabDisk
    $right=@(Get-Partition -DiskNumber $d.Number | Where-Object {$_.Offset -eq ($a.Offset+$a.Size)})
    Assert ($right.Count -eq 1) 'No directly adjacent partition on right.'
    $b=Read-DataPart $right[0].PartitionNumber
    $av=$a|Get-Volume;$bv=$b|Get-Volume
    Assert ($av.FileSystem -eq 'NTFS' -and $bv.FileSystem -eq 'NTFS') 'Merge requires NTFS volumes.'
    $br=Get-PartLetter $b
    Assert (@(Get-ChildItem -LiteralPath $br -Force -ErrorAction Stop | Where-Object {$_.Name -notin @('System Volume Information','$RECYCLE.BIN')}).Count -eq 0) 'Right partition is not empty.'
    $combined=[uint64]($a.Size+$b.Size)
    # Non-transactional, LAB only, right is removed first. If resize fails, stop.
    Remove-Partition -InputObject (Read-DataPart $b.PartitionNumber) -Confirm:$false
    $a=Read-DataPart $a.PartitionNumber
    $lim=Get-PartitionSupportedSize -InputObject $a
    Assert ($combined -le $lim.SizeMax) 'Right removed in LAB; resize unsupported, inspect lab.'
    Resize-Partition -InputObject $a -Size $combined;Report
  }
  'Delete' {
    Confirm-Op;$p=Read-DataPart (Number $env:KAW5_PART 1 128)
    Remove-Partition -InputObject $p -Confirm:$false
    Report
  }
  'Capture' {
    Confirm-Op;$p=Read-DataPart (Number $env:KAW5_PART 1 128)
    $source=Get-PartLetter $p
    $out=Join-Path (Get-SessionRoot) ('capture-'+[Guid]::NewGuid().ToString('N')+'.wim')
    Native 'dism.exe' @('/Capture-Image',"/ImageFile:$out","/CaptureDir:$source",'/Name:KAW5-LAB','/Compress:fast','/CheckIntegrity','/Verify')
    Native 'dism.exe' @('/Get-ImageInfo',"/ImageFile:$out")
    Get-FileHash -LiteralPath $out -Algorithm SHA256
  }
  'Apply' {
    Confirm-Op
    $path=ImageFile $env:KAW5_IMAGE
    $p=Read-DataPart (Number $env:KAW5_PART 1 128);$target=Get-PartLetter $p
    $vol=$p | Get-Volume
    Assert ($vol.FileSystem -eq 'NTFS') 'Apply requires NTFS.'
    Assert (@(Get-ChildItem -LiteralPath $target -Force -ErrorAction Stop | Where-Object {$_.Name -notin @('System Volume Information','$RECYCLE.BIN')}).Count -eq 0) 'Target must be empty.'
    # Do not apply over data or an existing Windows directory.
    $idx=Number $env:KAW5_INDEX 1 128
    Native 'dism.exe' @('/Get-ImageInfo',"/ImageFile:$path","/Index:$idx")
    Native 'dism.exe' @('/Apply-Image',"/ImageFile:$path","/Index:$idx","/ApplyDir:$target",'/CheckIntegrity','/Verify')
    'Applied to LAB partition only. Not a verified bootable system.'
  }
  'Boot' {
    Confirm-Op
    $d=Read-LabDisk;Assert ($d.PartitionStyle -eq 'GPT') 'UEFI LAB requires GPT.'
    $p=Read-DataPart (Number $env:KAW5_PART 1 128);$root=Get-PartLetter $p
    $win=Join-Path $root 'Windows'
    Assert (Test-Path -LiteralPath (Join-Path $win 'System32\config\SYSTEM') -PathType Leaf) 'Apply a complete Windows image to LAB first.'
    # Only create a new EFI lab partition, never modify an existing one.
    Assert (@(Get-Partition -DiskNumber $d.Number | Where-Object {([string]$_.GptType).Trim('{}') -ieq 'c12a7328-f81f-11d2-ba4b-00a0c93ec93b'}).Count -eq 0) 'EFI already exists; no automatic repair/overwrite.'
    $efi=New-Partition -InputObject (Read-LabDisk) -Size 300MB -GptType '{c12a7328-f81f-11d2-ba4b-00a0c93ec93b}' -AssignDriveLetter
    $efiRoot=Get-PartLetter $efi
    Format-Volume -Partition $efi -FileSystem FAT32 -NewFileSystemLabel 'KAW5EFI' -Confirm:$false | Out-Null
    $efiRoot=Get-PartLetter $efi
    # Explicit /s on the verified VHD prevents UEFI NVRAM entry creation.
    Native 'bcdboot.exe' @($win,'/s',$efiRoot.Substring(0,2),'/f','UEFI')
    'Boot files created on LAB EFI only. No host BCD / firmware change. Boot has not been integration tested.'
  }
  'Detach' {
    Confirm-Op;$null=Read-LabDisk
    Dismount-DiskImage -ImagePath (LabPath);'Lab detached. VHDX preserved.'
  }
  'Clone' {
    Confirm-Op;$vhd=LabPath
    Assert (Test-Path -LiteralPath $vhd -PathType Leaf) 'No lab file.'
    Assert (!(Get-DiskImage -ImagePath $vhd).Attached) 'Detach LAB before cloning.'
    $out=Join-Path (Get-SessionRoot) ('clone-'+[Guid]::NewGuid().ToString('N')+'.vhdx')
    [IO.File]::Copy($vhd,$out,$false)
    $a=(Get-FileHash -LiteralPath $vhd -Algorithm SHA256).Hash;$b=(Get-FileHash -LiteralPath $out -Algorithm SHA256).Hash
    Assert ($a -eq $b) 'Clone checksum mismatch; do not use clone.'
    "Verified VHDX file clone: $out (not physical SSD clone)"
  }
}
