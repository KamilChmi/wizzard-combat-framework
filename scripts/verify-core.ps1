param([switch] $SkipRestore)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $solution = 'Wizzard.Combat.Framework.slnx'
    $dotnet = (Get-Command dotnet -CommandType Application -ErrorAction Stop).Source
    function Invoke-Sdk {
        & $dotnet @args
        if ($LASTEXITCODE -ne 0) { throw "dotnet $($args -join ' ') exited with $LASTEXITCODE." }
    }
    Invoke-Sdk --version
    if (!$SkipRestore) { Invoke-Sdk restore $solution --locked-mode }
    Invoke-Sdk build $solution --configuration Release --no-restore -warnaserror
    Invoke-Sdk test $solution --configuration Release --no-build --results-directory artifacts/test-results --logger 'trx;LogFileName=combat.trx'
    Invoke-Sdk run --project src/Wizzard.Combat.Demo/Wizzard.Combat.Demo.csproj --configuration Release --no-build
}
finally { Pop-Location }
