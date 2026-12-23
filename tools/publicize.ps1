# Makes a copy of a game assembly in which everything is public, so the compiler lets the mod use the game's private parts.
# The copy is only used while building. Never share it: it is the game's own code.
param($In, $Out, $Core, $Managed)
$ErrorActionPreference = 'Stop'
Add-Type -Path (Join-Path $Core 'Mono.Cecil.dll')
$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.AddSearchDirectory($Managed)
$resolver.AddSearchDirectory($Core)
$reader = New-Object Mono.Cecil.ReaderParameters
$reader.AssemblyResolver = $resolver
$module = [Mono.Cecil.ModuleDefinition]::ReadModule($In, $reader)
foreach ($type in $module.GetTypes()) {
    if ($type.IsNested) { $type.IsNestedPublic = $true } else { $type.IsPublic = $true }
    $events = @{}
    foreach ($e in $type.Events) { $events[$e.Name] = 1 }
    foreach ($f in $type.Fields) { if (-not $events[$f.Name]) { $f.IsPublic = $true } }
    foreach ($m in $type.Methods) { $m.IsPublic = $true }
}
$module.Write($Out)
