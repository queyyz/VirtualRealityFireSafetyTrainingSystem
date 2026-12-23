# Compiles the Unity-free core rules (C# 5) in memory with Windows PowerShell 5.1 and runs the checks.
# Usage (Windows PowerShell 5.1, not pwsh 7):  powershell -ExecutionPolicy Bypass -File Tools\CoreTestRunner\run-tests.ps1
$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$sources = @(Get-ChildItem (Join-Path $root 'Assets\FireSafetyTraining\Scripts\Core') -Filter *.cs | ForEach-Object { $_.FullName })
$sources += Join-Path $PSScriptRoot 'CoreScenarioChecks.cs'
$sources += Join-Path $PSScriptRoot 'Program.cs'

# Read as UTF-8 so Thai strings survive, then compile in memory (no .exe on disk to be blocked).
# One compilation unit: hoist the top-level using directives above all namespaces.
$usings = New-Object System.Collections.Generic.SortedSet[string]
$bodies = foreach ($file in $sources) {
    $lines = [System.IO.File]::ReadAllLines($file, [System.Text.Encoding]::UTF8)
    foreach ($line in $lines) {
        if ($line -match '^using [\w\.]+;\s*$') { [void]$usings.Add($line.Trim()) } else { $line }
    }
}
Add-Type -TypeDefinition ((@($usings) + $bodies) -join "`n") -Language CSharp
$exitCode = [Program]::Main()
exit $exitCode
