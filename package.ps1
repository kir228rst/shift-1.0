[CmdletBinding()]
param([string]$Compiler)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Set-StrictMode -Version Latest
Push-Location $PSScriptRoot
try {
    & "$PSScriptRoot\build.ps1" -Test
    & "$PSScriptRoot\build.ps1"
    if (!$Compiler) {
        $tools = Join-Path $PSScriptRoot 'bin\Tools.InnoSetup.6.7.3'
        $archive = "$tools.zip"
        $expected = 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'
        if (!(Test-Path -LiteralPath $archive)) {
            Invoke-WebRequest -UseBasicParsing -Uri 'https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg' -OutFile $archive
        }
        if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expected) { throw 'Unexpected installer tools package hash' }
        Expand-Archive -LiteralPath $archive -DestinationPath $tools -Force
        $Compiler = Join-Path $tools 'tools\ISCC.exe'
    }
    & $Compiler /Qp "$PSScriptRoot\setup.iss"
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed' }
    $version = [Reflection.AssemblyName]::GetAssemblyName("$PSScriptRoot\bin\Shift.exe").Version
    $label = if ($version.Build -eq 0) { $version.ToString(2) } else { $version.ToString(3) }
    if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -ne "v$label") {
        throw 'Tag and assembly versions differ'
    }
    $artifacts = "bin\SHIFT-$label-Setup-x64.exe", 'bin\Shift.exe'
    $artifacts | ForEach-Object {
        $sum = Get-FileHash -LiteralPath $_ -Algorithm SHA256
        "$($sum.Hash)  $(Split-Path -Leaf $sum.Path)"
    } | Set-Content 'bin\SHA256SUMS.txt' -Encoding ASCII
} finally { Pop-Location }
