param([switch]$Live)
$ErrorActionPreference = 'Stop'
if ($Live -and !$env:OPENAI_API_KEY) { throw 'Set OPENAI_API_KEY for the live smoke test.' }
$root = (Resolve-Path "$PSScriptRoot/..").Path
$folder = Join-Path $root 'artifacts/playground'
dotnet publish "$root/src/Playground" -c Release -o $folder -v:q
if ($LASTEXITCODE) { throw 'Publish failed.' }
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
$port = $listener.LocalEndpoint.Port
$listener.Stop()
$url = "http://127.0.0.1:$port"
$arguments = @('Playground.dll', '--urls', $url, "--EnableOpenAI=$($Live.IsPresent)")
$settings = @{ FilePath='dotnet'; ArgumentList=$arguments; WorkingDirectory=$folder; PassThru=$true }
if ($IsWindows) { $settings.WindowStyle='Hidden' }
$server = Start-Process @settings
try {
    for ($i = 0; $i -lt 100; $i++) {
        if ($server.HasExited) { throw 'Published host stopped early.' }
        try {
            $page = Invoke-WebRequest $url -TimeoutSec 2
            break
        } catch { Start-Sleep -Milliseconds 200 }
    }
    if ($page.Content -notmatch 'SealVector') { throw 'Missing start page.' }
    $name = if ($Live) { 'Manchester Utd Football Club' } else { 'Man Utd' }
    $body = @{ text=$name; topK=5 } | ConvertTo-Json
    $result = Invoke-RestMethod "$url/api/collections/teams/search" -Method Post -Body $body -ContentType 'application/json'
    if ($result.hits.Count -ne 5 -or $result.hits[0].id -ne 'mun') { throw 'Unexpected search results.' }
    if (($result.tokens -gt 0) -ne $Live.IsPresent) { throw 'Unexpected live usage.' }
    Write-Output "Published host returned Manchester United first. Billed tokens $($result.tokens)."
} finally {
    if (!$server.HasExited) { $server.Kill($true) }
    $server.Dispose()
}
