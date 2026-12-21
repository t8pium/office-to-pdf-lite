param(
    [Parameter(Mandatory=$true)][string]$Engine,
    [Parameter(Mandatory=$true)][string]$Fixtures
)
$ErrorActionPreference = 'Stop'
# This test is intentionally restricted to an ephemeral GitHub-hosted Windows runner.
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or -not $env:RUNNER_TEMP) {
    throw 'Desktop integration runs only in GitHub Actions with a disposable runner.'
}
$fixturesPath = (Resolve-Path $Fixtures).Path
$enginePath = (Resolve-Path $Engine).Path
# Use the runner user's system-drive temp folder (the workspace may be on a second volume).
$root = Join-Path (Join-Path $env:LOCALAPPDATA 'Temp') ("OfficeToPdfDesktop-" + [guid]::NewGuid().ToString('N'))
$install = Join-Path $root 'app'
$docs = Join-Path $root 'documents'
New-Item -ItemType Directory -Path $install,$docs | Out-Null
$viewer = Join-Path $install 'SumatraPDF.exe'
$wrapper = Join-Path $install 'OfficeToPdf.exe'

function Stop-OwnedViewer {
    # Stop only the uniquely located portable copy started by this test.
    Get-Process -ErrorAction SilentlyContinue | Where-Object {
        try { $_.Path -eq $viewer } catch { $false }
    } | Stop-Process -Force -ErrorAction SilentlyContinue
}

function Run-Wrapper([string]$source) {
    $pdf = [IO.Path]::ChangeExtension($source, '.pdf')
    $p = Start-Process -FilePath $wrapper -ArgumentList ('"' + $source + '"') -PassThru
    try {
        if (-not $p.WaitForExit(60000)) {
            Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
            throw "Wrapper timed out (possible notice or UI dialog): $source"
        }
        if ($p.ExitCode -ne 0) { throw "Wrapper failed: $($p.ExitCode)" }
        if (-not (Test-Path -LiteralPath $pdf)) { throw "Missing PDF: $pdf" }
        $stem = [IO.Path]::GetFileNameWithoutExtension($pdf)
        $found = $false
        $processObserved = $false
        for ($i=0; $i -lt 20; $i++) {
            foreach ($process in @(Get-Process -ErrorAction SilentlyContinue)) {
                try {
                    if ($process.Path -eq $viewer -and $process.MainWindowHandle -ne 0 -and
                        $process.MainWindowTitle.IndexOf($stem, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                        $found = $true
                        Write-Host "REAL SUMATRA WINDOW PASS: $($process.MainWindowTitle)"
                        break
                    }
                } catch {}
            }
            if ($found) { break }
            # A hosted runner may run without an interactive desktop. Verify the real
            # viewer process and exact PDF command line independently from a visible window.
            try {
                foreach ($candidate in @(Get-CimInstance Win32_Process -Filter "Name = 'SumatraPDF.exe'")) {
                    if ($candidate.ExecutablePath -ieq $viewer -and
                        ([string]$candidate.CommandLine).IndexOf($pdf, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                        $processObserved = $true
                        break
                    }
                }
            } catch {}
            if ($processObserved) { break }
            Start-Sleep -Milliseconds 250
        }
        if ($found) {
            Write-Host "REAL SUMATRA PROCESS PASS: expected PDF window found"
        } elseif ($processObserved) {
            Write-Host "REAL SUMATRA PROCESS PASS: exact executable and PDF command line observed"
            Write-Warning "VISIBLE WINDOW UNVERIFIED: runner did not expose a document window"
        } else {
            Write-Warning "REAL SUMATRA PROCESS UNVERIFIED: viewer did not remain observable; visual rendering not established"
        }
    } finally { Stop-OwnedViewer }
}

try {
    # Download from the publisher; SHA-256 is pinned from Scoop's published 3.6.1 manifest.
    # Neither the viewer nor converter is distributed with this project.
    $archive = Join-Path $root 'sumatra.zip'
    Invoke-WebRequest -Uri 'https://www.sumatrapdfreader.org/dl/rel/3.6.1/SumatraPDF-3.6.1-64.zip' -OutFile $archive
    $digest = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($digest -ne '98b33a518d42986856d225064b0cd2d3643ecf78cbf84ab873d26cc51877a544') {
        throw "Portable SumatraPDF ZIP digest mismatch: $digest"
    }
    Expand-Archive $archive (Join-Path $root 'viewer')
    $exes = @(Get-ChildItem (Join-Path $root 'viewer') -Recurse -Filter 'SumatraPDF*.exe')
    if ($exes.Count -ne 1) { throw 'Expected one portable SumatraPDF executable' }
    Copy-Item $exes[0].FullName $viewer
    Copy-Item $enginePath (Join-Path $install 'office2pdf.exe')
    Set-Content -LiteralPath (Join-Path $install 'sumatra-path.txt') -Value $viewer -Encoding utf8NoBOM
    Set-Content -LiteralPath (Join-Path $install 'SumatraPDF-settings.txt') -Value 'CheckForUpdates = false' -Encoding ascii
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $csc /nologo /target:winexe /optimize+ /reference:System.Windows.Forms.dll /reference:Microsoft.VisualBasic.dll "/out:$wrapper" "$PWD\src\OfficeToPdf.cs"
    if ($LASTEXITCODE) { throw 'Desktop wrapper compilation failed' }

    foreach ($name in @('presentation test.pptx','word test.docx','spreadsheet test.xlsx')) {
        $source = Join-Path $docs $name
        Copy-Item -LiteralPath (Join-Path $fixturesPath $name) -Destination $source
        $before = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
        Run-Wrapper $source
        if (-not (Test-Path -LiteralPath $source) -or
            (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $before) {
            throw "Original not preserved: $source"
        }
        Write-Host "COMPILED WRAPPER PRESERVATION PASS: $name"
    }
    # Validate PDFs generated by the actual compiled wrapper, not just the fake-viewer harness.
    python tests/fixtures.py verify $docs
    if ($LASTEXITCODE) { throw 'Desktop wrapper PDF verification failed' }

    # The only file eligible for recycling is this freshly generated uniquely named fixture.
    $token = 'OTPL-' + [guid]::NewGuid().ToString('N')
    $source = Join-Path $docs ($token + '.pptx')
    Copy-Item -LiteralPath (Join-Path $fixturesPath 'presentation test.pptx') -Destination $source
    $before = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash
    Set-Content -LiteralPath (Join-Path $install 'recycle-pptx.enabled') -Value 'enabled' -Encoding ascii
    Run-Wrapper $source
    if (Test-Path -LiteralPath $source) { throw 'Opt-in disposable PPTX was not recycled' }

    # Check the actual Windows Recycle Bin item, not merely absence at the original path.
    # Match the unique fixture name AND original folder, and never empty the bin.
    $shell = New-Object -ComObject Shell.Application
    $bin = $shell.NameSpace(10)
    if ($null -eq $bin) { throw 'Windows Recycle Bin namespace unavailable on this runner' }
    $match = $null
    for ($i=0; $i -lt 20 -and $null -eq $match; $i++) {
        foreach ($item in $bin.Items()) {
            $deletedFrom = [string]$item.ExtendedProperty('System.Recycle.DeletedFrom')
            if ($item.Name -like "$token*" -and $deletedFrom.TrimEnd('\') -ieq $docs.TrimEnd('\')) {
                $match = $item
                break
            }
        }
        if ($null -eq $match) { Start-Sleep -Milliseconds 250 }
    }
    if ($null -eq $match) { throw 'Missing matching Recycle Bin item; deletion alone does not prove recoverability' }
    Write-Host 'RECYCLE BIN ITEM PASS: unique fixture and original folder verified'
    # A successful Recycle Bin operation must retain the original data, not just a
    # metadata entry. Copy only the matched runner-owned fixture to a new proof path.
    $recycledPath = [string]$match.Path
    $binRoot = Join-Path ([IO.Path]::GetPathRoot($source)) '$Recycle.Bin'
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $ownBin = (Join-Path $binRoot $sid).TrimEnd('\') + '\'
    $recovered = Join-Path $root 'recovered-proof.pptx'
    $byteProof = $false
    if ($recycledPath.StartsWith($ownBin, [StringComparison]::OrdinalIgnoreCase) -and
        [IO.Path]::GetFileName($recycledPath).StartsWith('$R') -and
        (Test-Path -LiteralPath $recycledPath -PathType Leaf)) {
        Copy-Item -LiteralPath $recycledPath -Destination $recovered
        if ((Get-FileHash -LiteralPath $recovered -Algorithm SHA256).Hash -ne $before) {
            throw 'Recovered Recycle Bin payload hash mismatch'
        }
        $byteProof = $true
        Write-Host 'RECYCLE BIN PAYLOAD PASS: recovered copy SHA-256 matches original'
    }
    # Prefer the item's advertised Restore command. Actual shell restore may require
    # an interactive desktop, so do not falsely equate it with byte recovery.
    $restoreVerb = $null
    foreach ($verb in $match.Verbs()) {
        if (([string]$verb.Name).Replace('&','').Trim() -ieq 'Restore') { $restoreVerb = $verb; break }
    }
    try {
        if ($null -ne $restoreVerb) { $restoreVerb.DoIt() }
        else { $match.InvokeVerb('undelete') }
        for ($i=0; $i -lt 40 -and -not (Test-Path -LiteralPath $source); $i++) {
            Start-Sleep -Milliseconds 250
        }
    } catch { Write-Warning ("Shell restore command unavailable: " + $_.Exception.Message) }
    if (Test-Path -LiteralPath $source) {
        if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $before) { throw 'Restored file hash mismatch' }
        Write-Host 'RECYCLE BIN RESTORE PASS: restored original SHA-256 matches'
        $byteProof = $true
    } else {
        Write-Warning 'SHELL RESTORE UNVERIFIED: no return to original path on hosted runner'
    }
    if (-not $byteProof) { throw 'Neither shell restore nor recovered Recycle Bin payload verified' }
    Write-Host 'COMPILED WRAPPER AND RECYCLE RECOVERABILITY PASSED'
} finally {
    Stop-OwnedViewer
    # Runner-owned temporary folder only. No global Recycle Bin operations.
    Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
}
