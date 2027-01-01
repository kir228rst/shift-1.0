[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows x64 with .NET Framework 4.8 is required.' }
Push-Location $PSScriptRoot
try {
    $outDir = if ($Test) { 'bin\tests' } else { 'bin' }
    $null = New-Item -ItemType Directory -Force -Path $outDir
    $outDir = (Resolve-Path $outDir).Path
    $resource = Join-Path $outDir 'Shift.g.resources'
    $writer = New-Object System.Resources.ResourceWriter($resource)
    try {
        $fonts = Get-ChildItem -LiteralPath 'assets\fonts' -Filter '*.ttf' -File | Sort-Object Name
        if ($fonts.Count -ne 8) { throw 'Incomplete font bundle.' }
        foreach ($font in $fonts) { $writer.AddResource('ui/'+$font.Name, [IO.File]::OpenRead($font.FullName), $true) }
        $writer.Generate()
    } finally { $writer.Dispose() }

    $files = @(Get-ChildItem -LiteralPath src -Filter '*.cs' | ForEach-Object FullName)
    $refs = @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { "/r:$framework\WPF\$_.dll" }
    $exe = Join-Path $outDir 'Shift.exe'
    $flags = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',
        '/win32icon:assets\shift.ico','/win32manifest:assets\shift.manifest',"/out:$exe",
        "/resource:$resource,Shift.g.resources",'/resource:assets\notices.txt,notices.txt','/resource:CHANGELOG.md,changes.md',
        '/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Xaml.dll','/r:System.Drawing.dll')
    if ($Test) {
        $files += (Resolve-Path 'tests\Checks.cs').Path
        $flags += '/main:Checks'
    }
    & $compiler $flags $refs $files
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Write-Output "Built $exe"
    if ($Test) {
        $report = Join-Path $outDir 'checks.log'
        Set-Content -LiteralPath $report -Value 'Running checks' -Encoding UTF8
        $proc = Start-Process -FilePath $exe -WorkingDirectory $outDir -WindowStyle Hidden -PassThru
        if (!$proc.WaitForExit(60000)) { throw 'Test runner did not exit within 60 seconds.' }
        Get-Content -LiteralPath $report -Encoding UTF8
        if ($proc.ExitCode -ne 0 -or !(Select-String -LiteralPath $report -Pattern '^PASS$' -Quiet)) { throw 'Checks failed.' }
    }
} finally { Pop-Location }
