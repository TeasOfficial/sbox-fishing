// Runs inside an isolated load context containing the engine's own Roslyn and source generator.
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.IO;
using System.Linq;
using System.Text;

public static class GeneratorCheck
{
    public static string Compile(string code, string[] referencePaths)
    {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview).WithPreprocessorSymbols("SANDBOX");
        var files = Directory.GetFiles(code,"*.cs").OrderBy(p=>p)
            .Select(p=>CSharpSyntaxTree.ParseText(File.ReadAllText(p),options,p,Encoding.UTF8));
        var globals = CSharpSyntaxTree.ParseText("global using static Sandbox.Internal.GlobalGameNamespace;", options,"Imports.cs",Encoding.UTF8);
        var compilation = CSharpCompilation.Create("fishing",files.Append(globals),
            referencePaths.Select(p=>MetadataReference.CreateFromFile(p)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,concurrentBuild:false));
        GeneratorDriver runner=CSharpGeneratorDriver.Create(
            new Sandbox.Generator.SourceGenerator().AsSourceGenerator()).WithUpdatedParseOptions(options);
        runner=runner.RunGeneratorsAndUpdateCompilation(compilation,out var generated,out var issues);
        using var output = new MemoryStream();
        var result=generated.Emit(output);
        var errors=issues.Concat(result.Diagnostics)
            .Where(i=>i.Severity==DiagnosticSeverity.Error || i.Severity==DiagnosticSeverity.Warning).ToArray();
        if(!result.Success || errors.Length!=0)throw new Exception(string.Join("\n",errors.Take(8).Select(i=>i.ToString())));
        return $"PASS engine Roslyn and Sandbox.Generator, {runner.GetRunResult().GeneratedTrees.Length} generated sources, {output.Length} bytes in memory";
    }
}
