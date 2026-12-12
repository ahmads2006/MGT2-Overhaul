$gameDir = "F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2"
$managedDir = Join-Path $gameDir "Mad Games Tycoon 2_Data\Managed"
$bepInExDir = Join-Path $gameDir "BepInEx\core"

$loadedAssemblies = @{}

function LoadAssemblyFromPath($name, $path) {
    if (Test-Path $path) {
        $bytes = [System.IO.File]::ReadAllBytes($path)
        $asm = [System.Reflection.Assembly]::Load($bytes)
        $loadedAssemblies[$name] = $asm
        $loadedAssemblies[$asm.FullName] = $asm
        return $asm
    }
    return $null
}

LoadAssemblyFromPath "netstandard" (Join-Path $managedDir "netstandard.dll") | Out-Null
LoadAssemblyFromPath "UnityEngine" (Join-Path $managedDir "UnityEngine.dll") | Out-Null
LoadAssemblyFromPath "UnityEngine.CoreModule" (Join-Path $managedDir "UnityEngine.CoreModule.dll") | Out-Null
LoadAssemblyFromPath "Assembly-CSharp" (Join-Path $managedDir "Assembly-CSharp.dll") | Out-Null
LoadAssemblyFromPath "Newtonsoft.Json" (Join-Path $managedDir "Newtonsoft.Json.dll") | Out-Null
LoadAssemblyFromPath "BepInEx" (Join-Path $bepInExDir "BepInEx.dll") | Out-Null
LoadAssemblyFromPath "0Harmony" (Join-Path $bepInExDir "0Harmony.dll") | Out-Null

$isResolving = $false
[System.AppDomain]::CurrentDomain.add_AssemblyResolve({
    param($sender, $evArgs)
    if ($isResolving -or $null -eq $evArgs -or [string]::IsNullOrEmpty($evArgs.Name)) { return $null }
    $isResolving = $true
    try {
        $shortName = $evArgs.Name.Split(',')[0]
        if ($loadedAssemblies.ContainsKey($shortName)) {
            return $loadedAssemblies[$shortName]
        }
        if ($loadedAssemblies.ContainsKey($evArgs.Name)) {
            return $loadedAssemblies[$evArgs.Name]
        }
        # Check if file exists in managedDir
        $candidate = Join-Path $managedDir "$shortName.dll"
        if (Test-Path $candidate) {
            return LoadAssemblyFromPath $shortName $candidate
        }
        return $null
    }
    finally {
        $isResolving = $false
    }
})

# Now load and run MGT2_OverhaulMod
$modAsm = LoadAssemblyFromPath "MGT2_OverhaulMod" "F:\Games-Mood\MGT2_OverhaulMod\bin\Debug\MGT2_OverhaulMod.dll"
$runnerType = $modAsm.GetType("MGT2_OverhaulMod.Tests.TestRunner")

$mainMethod = $runnerType.GetMethod("Main", [System.Reflection.BindingFlags]'Public,Static')
$argsArray = [string[]]@()
$mainMethod.Invoke($null, @(,$argsArray))
