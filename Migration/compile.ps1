# Low-load compile using the installed engine reference assemblies. Does not launch the game.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName Microsoft.CodeAnalysis.CSharp
$root=Split-Path -Parent $PSScriptRoot
$code=Join-Path $root 'Code'
$engine=$env:FACEPUNCH_ENGINE
if(!$engine){$engine=[Environment]::GetEnvironmentVariable('FACEPUNCH_ENGINE','User')}
$lib=Join-Path $engine 'bin/managed'
$refs=[System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$files=Get-ChildItem -LiteralPath "$PSHOME/ref" -Filter '*.dll'
foreach($file in $files){$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))}
foreach($name in 'Sandbox.System','Sandbox.Engine','Sandbox.Filesystem','Sandbox.Reflection','Sandbox.Mounting','Microsoft.AspNetCore.Components') {
    $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $lib ($name+'.dll'))))
}
$trees=[System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText('global using static Sandbox.Internal.GlobalGameNamespace;'))
foreach($src in Get-ChildItem $code -Filter '*.cs' -File) {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([System.IO.File]::ReadAllText($src.FullName),$null,$src.Name))
}
$opts=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithConcurrentBuild($false)
$comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('fishing',$trees,$refs,$opts)
$stream=[System.IO.MemoryStream]::new()
try {
    $result=$comp.Emit($stream)
    $issues=@($result.Diagnostics | Where-Object {$_.Severity -in 'Error','Warning'})
    $issues | Select-Object -First 12 | ForEach-Object {$_.ToString()}
    if(!$result.Success){throw "Failed to compile fishing. $($issues.Count) diagnostics."}
    Write-Output "PASS $($trees.Count-1) C# files compiled with engine references, $($issues.Count) warnings"
    $scene=Get-Content -LiteralPath (Join-Path $root 'Assets/scenes/gm_water.scene') -Raw | ConvertFrom-Json
    $known=@{}
    foreach($node in $scene.GameObjects.Components){
        if(!$known.ContainsKey($node.__type)){
            $type=$comp.GetTypeByMetadataName($node.__type)
            if(!$type){throw "Unknown scene component $($node.__type)"}
            $members=@()
            while($type){
                foreach($symbol in ([Microsoft.CodeAnalysis.INamespaceOrTypeSymbol]$type).GetMembers()){
                    $entry=[Microsoft.CodeAnalysis.ISymbol]$symbol
                    if($entry.Kind -in 'Property','Field'){$members+=$entry.Name}
                }
                $type=([Microsoft.CodeAnalysis.ITypeSymbol]$type).BaseType
            }
            $known[$node.__type]=$members
        }
        foreach($key in $node.PSObject.Properties.Name){
            if($key -notmatch '^__' -and $key -cnotin $known[$node.__type]){throw "Unknown property $($node.__type).$key"}
        }
    }
    Write-Output "PASS $($known.Count) scene component types and member names against SDK"
    # PowerShell's bundled compiler is older than the one used by Sandbox.Generator.
    # Build a small runner in memory, then load it with the matching SDK assemblies.
    $context=[System.Runtime.Loader.AssemblyLoadContext]::new('Fishing.Offline',$true)
    try {
        $runRefs=[System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
        foreach($file in $files){$runRefs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))}
        foreach($name in 'Microsoft.CodeAnalysis','Microsoft.CodeAnalysis.CSharp','Sandbox.Generator'){
            $path=Join-Path $lib ($name+'.dll')
            $runRefs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($path))
            $null=$context.LoadFromAssemblyPath($path)
        }
        $runner=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText((Get-Content (Join-Path $PSScriptRoot 'GeneratorCheck.cs') -Raw))
        $build=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('GeneratorCheck',[Microsoft.CodeAnalysis.SyntaxTree[]]@($runner),$runRefs,$opts)
        $stream.SetLength(0)
        $result=$build.Emit($stream)
        if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
        $stream.Position=0
        $entry=$context.LoadFromStream($stream).GetType('GeneratorCheck').GetMethod('Compile')
        $entry.Invoke($null,@([string]$code, [string[]]$refs.Display))
    } finally {$context.Unload()}
} finally {$stream.Dispose()}
