using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;
using Xunit;

namespace SpatialLife.ArchitectureTests;

/// <summary>
/// Enforces docs/architecture/modules.md: module references follow core/module-dependencies.json,
/// csproj and asmdef stay in sync, and no core source touches UnityEngine.
/// </summary>
public class ModuleBoundaryTests
{
    private static readonly string CoreDir = FindCoreDir();
    private static readonly string SrcDir = Path.Combine(CoreDir, "src");

    private static string FindCoreDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "module-dependencies.json")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("core/module-dependencies.json not found");
    }

    private static Dictionary<string, string[]> AllowedReferences()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(CoreDir, "module-dependencies.json")));
        return doc.RootElement.GetProperty("modules").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }

    public static IEnumerable<object[]> Modules() =>
        Directory.GetDirectories(SrcDir).Select(d => new object[] { Path.GetFileName(d) });

    [Theory]
    [MemberData(nameof(Modules))]
    public void CsprojReferencesMatchAllowedList(string module)
    {
        var csproj = XDocument.Load(Path.Combine(SrcDir, module, module + ".csproj"));
        var refs = csproj.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(r.Attribute("Include")!.Value))
            .OrderBy(x => x).ToArray();
        Assert.Equal(AllowedReferences()[module].OrderBy(x => x), refs);
    }

    [Theory]
    [MemberData(nameof(Modules))]
    public void AsmdefMatchesCsprojAndHasNoEngineReferences(string module)
    {
        using var asm = JsonDocument.Parse(File.ReadAllText(Path.Combine(SrcDir, module, module + ".asmdef")));
        var refs = asm.RootElement.GetProperty("references").EnumerateArray().Select(v => v.GetString()!).OrderBy(x => x);
        Assert.Equal(AllowedReferences()[module].OrderBy(x => x), refs);
        Assert.True(asm.RootElement.GetProperty("noEngineReferences").GetBoolean(), $"{module}.asmdef must set noEngineReferences");
    }

    // S01-AC-17: the shared contracts stay free of third-party packages.
    [Fact]
    public void AbstractionsHasNoPackageReferences()
    {
        var module = "SpatialLife.Abstractions";
        var csproj = XDocument.Load(Path.Combine(SrcDir, module, module + ".csproj"));
        Assert.Empty(csproj.Descendants("PackageReference"));
        using var asm = JsonDocument.Parse(File.ReadAllText(Path.Combine(SrcDir, module, module + ".asmdef")));
        Assert.Empty(asm.RootElement.GetProperty("precompiledReferences").EnumerateArray());
    }

    [Fact]
    public void CoreSourcesDoNotUseUnityEngine()
    {
        var offenders = Directory.GetFiles(SrcDir, "*.cs", SearchOption.AllDirectories)
            .Where(f => File.ReadAllText(f).Contains("UnityEngine"))
            .ToArray();
        Assert.Empty(offenders);
    }
}
