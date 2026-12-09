param(
    [Parameter(Mandatory=$true)][string]$Serial,
    [string]$Adb='adb.exe',
    [string]$OutputDirectory='.tools/diagnostics'
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if(Get-Process DesktopDeck -ErrorAction SilentlyContinue){throw 'First, select "Exit" from the Desktop Deck system tray icon. The collector uses a separate, temporary connection.'}
$destination=if([IO.Path]::IsPathRooted($OutputDirectory)){$OutputDirectory}else{Join-Path $root $OutputDirectory}
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$utf8=[Text.UTF8Encoding]::new($false,$true)
function Send-Frame($stream,$message){
    $bytes=$utf8.GetBytes(($message|ConvertTo-Json -Compress -Depth 8)+"`n")
    if($bytes.Length -gt 65536){throw 'Outgoing diagnostic frame too large'}
    $stream.Write($bytes,0,$bytes.Length);$stream.Flush()
}
function Read-Frame($stream){
    $frame=[IO.MemoryStream]::new()
    try{
        while($true){
            $value=$stream.ReadByte()
            if($value -lt 0){throw 'The tablet closed the connection while reading the log'}
            if($value -eq 10){return ($utf8.GetString($frame.ToArray())|ConvertFrom-Json)}
            if($frame.Length -ge 65536){throw 'Incoming diagnostic frame exceeds 64 KiB'}
            $frame.WriteByte([byte]$value)
        }
    }finally{$frame.Dispose()}
}
$port=$null;$client=$null;$inputStream=$null
try{
    & $Adb -s $Serial shell am start -n local.desktopdeck.probe/.DeckActivity
    if($LASTEXITCODE -ne 0){throw 'Failed to open Desktop Deck on the tablet'}
    $port=((& $Adb -s $Serial forward tcp:0 tcp:8765)|Out-String).Trim()
    if($LASTEXITCODE -ne 0 -or $port -notmatch '^\d{1,5}$' -or [int]$port -lt 1 -or [int]$port -gt 65535){throw 'ADB forward failed'}
    $client=[Net.Sockets.TcpClient]::new();$client.Connect('127.0.0.1',[int]$port)
    $stream=$client.GetStream();$stream.ReadTimeout=10000;$stream.WriteTimeout=10000
    $inputStream=[IO.BufferedStream]::new($stream,8192)
    $hello=[Guid]::NewGuid().ToString('N')
    Send-Frame $stream @{v=1;type='hello';id=$hello;protocol=1}
    $ack=Read-Frame $inputStream
    if($ack.type -ne 'hello_ack' -or $ack.id -ne $hello){throw 'Unexpected handshake response'}
    $request=[Guid]::NewGuid().ToString('N')
    Send-Frame $stream @{v=1;type='diagnostics_request';id=$request}
    for($i=0;$i -lt 16;$i++){
        $message=Read-Frame $inputStream
        if($message.type -eq 'diagnostics' -and $message.id -eq $request){
            $text=[string]$message.text;if($text.Length -gt 18000){throw 'Diagnostic text too large'}
            $path=Join-Path $destination ('tablet-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.jsonl')
            [IO.File]::WriteAllText($path,$text,$utf8)
            Write-Output "Журнал сохранён: $path";Write-Output $text;return
        }
    }
    throw 'No response received for diagnostics request'
}finally{
    if($inputStream){$inputStream.Dispose()};if($client){$client.Dispose()}
    if($port -match '^\d{1,5}$'){& $Adb -s $Serial forward --remove "tcp:$port" | Out-Null}
}
