# Run in PowerShell 7. The archived source is compiled only for this benchmark.
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $revision = 'c1b724b68e064b8caf48b39b57aff36054469def'
    $folder = Join-Path $PSScriptRoot 'obj/Baseline'
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    foreach ($stem in 'GeminiChatSession','GeminiChatSession.Member','GeminiChatSession.Staff','GeminiChatSession.Trainer','GeminiChatSession.Admin','ChatbotBLL') {
        $source = git show "${revision}:QuanLyGym/QuanLyGym.BLL/Services/$stem.cs"
        if ($LASTEXITCODE -ne 0) { throw "Missing baseline $stem" }
        $code = ($source -join "`n").Replace('GeminiChatSession','BaselineSession').Replace('ChatbotBLL','BaselineChatbot')
        $code = $code.Replace('new AppDbContext()', 'new global::SandboxDb()')
        if ($code -match 'new\s+AppDbContext') { throw 'Unexpected database construction' }
        $code = $code.Replace('using var response = await Client.SendAsync(request, token);','global::Comparison.ModelCalls++;
        using var response = await Client.SendAsync(request, token);')
        Set-Content -LiteralPath (Join-Path $folder "$stem.cs") -Value $code -Encoding utf8
    }
    dotnet run --no-restore --property:CompareChat=true -- --compare
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark failed' }
} finally { Pop-Location }
