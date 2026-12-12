$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'build') -Force | Out-Null
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /target:winexe /out:build\GlucoTray-0.3.3.exe /win32manifest:app.manifest /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll GlucoTray.cs NetworkRequest.cs
    if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed' }
    & $compiler /nologo /target:winexe /out:build\GlucoTray-Setup-0.3.3.exe /win32manifest:app.manifest /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /resource:build\GlucoTray-0.3.3.exe,GlucoTray.exe /resource:README-0.3.3.txt,README.txt Setup.cs
    if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
    foreach ($item in @('GlucoTray-0.3.3.exe', 'GlucoTray-Setup-0.3.3.exe')) {
        $check = Start-Process -FilePath (Join-Path "$PSScriptRoot\build" $item) -ArgumentList '--self-test' -WindowStyle Hidden -PassThru -Wait
        if ($check.ExitCode -ne 0) { throw "Self-test failed: $item" }
        Write-Output "PASS: $item"
    }
    & $compiler /nologo /target:exe /out:build\NetworkTests.exe NetworkRequest.cs NetworkTests.cs
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
    & .\build\NetworkTests.exe
    if ($LASTEXITCODE -ne 0) { throw 'Network tests failed' }
} finally { Pop-Location }

