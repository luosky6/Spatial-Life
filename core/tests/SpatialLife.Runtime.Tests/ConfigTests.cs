using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using SpatialLife.Abstractions.Config;
using SpatialLife.Infrastructure.Config;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Runtime.Tests;

/// <summary>S02-AC-01..AC-05: layered config loading, merge rules, strict validation.</summary>
public class ConfigTests
{
    private const string Plaintext = "sk-abcdefghijklmnopqrstuvwxyz123456";

    private static ConfigException Fails(string localYaml, string profile = "dev", string localName = "local.yaml") =>
        Assert.Throws<ConfigException>(() => ConfigLoader.Load(new RepoConfigSource(localYaml, localName), profile));

    private static InMemoryConfigSource Tiny(string? profile = null, string? local = null, string? schema = null) =>
        new(
            defaults: new[] { new ConfigDocument("t.yaml", "t:\n  a: 1\n  s: x\n  list: [a, b, c]\n  obj:\n    p: 1\n    q: 2\n") },
            schemas: new Dictionary<string, string> { ["t"] = schema ?? TinySchema },
            profiles: profile == null ? null : new Dictionary<string, ConfigDocument> { ["p"] = new ConfigDocument("p.yaml", profile) },
            local: local == null ? null : new ConfigDocument("local.yaml", local));

    private const string TinySchema = @"{
      ""type"": ""object"", ""additionalProperties"": false, ""required"": [""a"", ""s"", ""list"", ""obj""],
      ""properties"": {
        ""a"": {""type"": ""integer"", ""minimum"": 0}, ""s"": {""type"": ""string""},
        ""list"": {""type"": ""array"", ""items"": {""type"": ""string""}},
        ""obj"": {""type"": ""object"", ""additionalProperties"": false, ""required"": [""p"", ""q""],
          ""properties"": {""p"": {""type"": ""integer""}, ""q"": {""type"": ""integer""}}}}}";

    // ---- AC-01 ----

    [Theory]
    [InlineData("dev")]
    [InlineData("quest-lite")]
    [InlineData("pc-full")]
    public void Ac01_RepoProfilesLoad(string profile)
    {
        var root = ConfigLoader.Load(new RepoConfigSource(), profile);
        Assert.Equal("", root.Path);
        Assert.Equal("runtime", root.Section("runtime").Path);
        Assert.Equal(300, root.Section("runtime").GetInt("storage.snapshot_interval_s"));
        Assert.True(root.Section("privacy").GetBool("log_redaction"));
    }

    [Fact]
    public void Ac01_ProfileDifferencesAppearInMergedTree()
    {
        var dev = ConfigLoader.Load(new RepoConfigSource(), "dev");
        var quest = ConfigLoader.Load(new RepoConfigSource(), "quest-lite");
        var pc = ConfigLoader.Load(new RepoConfigSource(), "pc-full");

        Assert.Equal("debug", dev.Section("runtime").GetString("observability.log_level"));
        Assert.Equal("info", quest.Section("runtime").GetString("observability.log_level"));
        Assert.Equal("env", dev.Section("runtime").GetString("secrets.store"));
        Assert.Equal("platform", quest.Section("runtime").GetString("secrets.store"));
        Assert.Equal("mock", dev.Section("providers").GetString("llm.default"));
        Assert.Equal("deepseek", quest.Section("providers").GetString("llm.default"));
        Assert.Equal("quest", quest.Section("runtime").GetString("node_role"));
        Assert.Equal("pc", pc.Section("runtime").GetString("node_role"));
        Assert.Equal(4, pc.Section("runtime").GetInt("scheduler.max_concurrent_background"));
        Assert.Equal(2, quest.Section("runtime").GetInt("scheduler.max_concurrent_background"));
        Assert.Equal("disabled", dev.Section("spatial").GetString("detection.backend"));
        Assert.Equal("local", quest.Section("spatial").GetString("detection.backend"));
        Assert.Equal("pc", pc.Section("spatial").GetString("detection.backend"));
    }

    [Fact]
    public void Ac01_ObjectsMergeDeeplyScalarsAndArraysReplace()
    {
        var tree = ConfigLoader.Load(Tiny(profile: "t:\n  list: [z]\n  obj:\n    q: 20\n", local: "t:\n  a: 5\n"), "p").Section("t");
        Assert.Equal(5, tree.GetInt("a"));                         // local replaces default scalar
        Assert.Equal("x", tree.GetString("s"));                    // untouched key survives
        Assert.Equal(new[] { "z" }, tree.GetStringList("list").ToArray()); // array replaced as a whole
        Assert.Equal(1, tree.GetInt("obj.p"));                     // sibling keys kept (deep merge)
        Assert.Equal(20, tree.GetInt("obj.q"));
    }

    [Fact]
    public void Ac01_LocalLayerIsOptionalAndWinsOverProfile()
    {
        Assert.Equal(1, ConfigLoader.Load(Tiny(profile: "t:\n  a: 1\n"), "p").Section("t").GetInt("a"));
        Assert.Equal(7, ConfigLoader.Load(Tiny(profile: "t:\n  a: 1\n", local: "t:\n  a: 7\n"), "p").Section("t").GetInt("a"));
    }

    [Fact]
    public void Ac01_ViewReportsTypedValuesAndMissingKeysThrow()
    {
        var t = ConfigLoader.Load(Tiny(), null).Section("t");
        Assert.True(t.Has("obj.p"));
        Assert.False(t.Has("obj.nope"));
        Assert.Equal(new[] { "a", "s", "list", "obj" }.OrderBy(x => x), t.Keys.OrderBy(x => x));
        Assert.Equal(1.0, t.GetNumber("a"));
        Assert.Throws<ConfigException>(() => t.GetInt("nope"));
        Assert.Throws<ConfigException>(() => t.GetBool("a"));
        Assert.Throws<ConfigException>(() => t.Section("nope"));
    }

    [Fact]
    public void Ac01_UnknownProfileIsAnError()
    {
        var ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(new RepoConfigSource(), "no-such-profile"));
        Assert.Contains("no-such-profile", ex.Message);
    }

    // ---- AC-02 ----

    [Fact]
    public void Ac02_UnknownKeyInProfileNamesFileAndFullKeyPath()
    {
        var ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(Tiny(profile: "t:\n  obj:\n    extra: 1\n"), "p"));
        var e = Assert.Single(ex.Errors);
        Assert.Equal("p.yaml", e.File);
        Assert.Equal("t.obj.extra", e.KeyPath);
    }

    [Fact]
    public void Ac02_UnknownKeyInLocalAndUnknownSection()
    {
        var ex = Fails("runtime:\n  nope: 1\nbogus:\n  x: 1\n", localName: "my-local.yaml");
        Assert.All(ex.Errors, e => Assert.Equal("my-local.yaml", e.File));
        Assert.Equal(new[] { "bogus", "runtime.nope" }, ex.Errors.Select(e => e.KeyPath).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void Ac02_DefaultsMissingARequiredKeyFailsSchema()
    {
        var source = new InMemoryConfigSource(
            new[] { new ConfigDocument("t.yaml", "t:\n  a: 1\n  s: x\n  list: []\n") },   // obj missing
            new Dictionary<string, string> { ["t"] = TinySchema });
        var ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(source, null));
        Assert.Contains(ex.Errors, e => e.KeyPath == "t.obj");
    }

    [Fact]
    public void Ac02_SectionWithoutSchemaIsAnError()
    {
        var source = new InMemoryConfigSource(new[] { new ConfigDocument("t.yaml", "t:\n  a: 1\n") }, new Dictionary<string, string>());
        var ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(source, null));
        Assert.Contains(ex.Errors, e => e.KeyPath == "t");
    }

    // ---- AC-03 ----

    [Fact]
    public void Ac03_AllViolationsAreReportedTogetherWithKeyPathAndReason()
    {
        var text = File.ReadAllText(Path.Combine(Repo.ConfigFixtures, "multiple-violations.yaml"));
        var ex = Fails(text);
        Assert.Equal(6, ex.Errors.Count);
        Assert.All(ex.Errors, e =>
        {
            Assert.Equal("local.yaml", e.File);
            Assert.False(string.IsNullOrWhiteSpace(e.Message));
            Assert.NotEqual("", e.KeyPath);
        });
        Assert.Contains(ex.Errors, e => e.KeyPath == "permissions.virtual_assets.respect_user_locks");   // const
        Assert.Contains(ex.Errors, e => e.KeyPath == "runtime.observability.log_level");                 // enum
        Assert.Contains(ex.Errors, e => e.KeyPath == "runtime.scheduler.main_lane_budget_ms");           // maximum
        Assert.Contains(ex.Errors, e => e.KeyPath == "runtime.modules.spatial");                         // type
    }

    [Fact]
    public void Ac03_ArrayViolationsUseIndexedPaths()
    {
        var ex = Fails("spatial:\n  capture:\n    resolution: [0]\n");
        Assert.Equal(new[] { "spatial.capture.resolution", "spatial.capture.resolution[0]" },
            ex.Errors.Select(e => e.KeyPath).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void Ac03_YamlSyntaxErrorNamesFileAndLine()
    {
        var ex = Fails("runtime:\n  modules: [unclosed\n");
        var e = Assert.Single(ex.Errors);
        Assert.Equal("local.yaml", e.File);
        Assert.NotNull(e.Line);
        Assert.True(e.Line >= 1);
    }

    [Fact]
    public void Ac03_UnsupportedSchemaKeywordIsAnErrorNotIgnored()
    {
        var schema = TinySchema.Replace("\"required\":", "\"oneOf\": [{\"type\": \"object\"}], \"required\":");
        var ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(Tiny(schema: schema), "p"));
        Assert.Contains(ex.Errors, e => e.Message.Contains("oneOf"));
    }

    // ---- AC-04 ----

    [Theory]
    [InlineData("plaintext-api-key")]
    [InlineData("secret-like-value")]
    public void Ac04_PlaintextSecretsFailWithoutEchoingTheValue(string fixture)
    {
        var text = File.ReadAllText(Path.Combine(Repo.ConfigFixtures, fixture + ".yaml"));
        var ex = Fails(text);
        var secretLooking = text.Split('\n').Select(l => l.Split(':').Last().Trim()).First(v => v.StartsWith("sk-") || v.StartsWith("AKIA"));
        Assert.DoesNotContain(secretLooking, ex.Message);
        Assert.DoesNotContain(secretLooking, ex.ToString());
        Assert.All(ex.Errors, e => Assert.DoesNotContain(secretLooking, e.ToString()));
        Assert.NotEmpty(ex.Errors);
    }

    [Fact]
    public void Ac04_SecretReferenceIsAccepted()
    {
        var root = ConfigLoader.Load(new RepoConfigSource("providers:\n  llm:\n    deepseek:\n      api_key: secret://deepseek/other_key\n"), "dev");
        Assert.Equal("secret://deepseek/other_key", root.Section("providers").GetString("llm.deepseek.api_key"));
    }

    // ---- AC-05 ----

    [Fact]
    public void Ac05_UnquotedYaml11BoolWordsFailWithAHint()
    {
        var text = File.ReadAllText(Path.Combine(Repo.ConfigFixtures, "yaml11-bool-words.yaml"));
        var ex = Fails(text);
        Assert.Equal(4, ex.Errors.Count);
        Assert.All(ex.Errors, e => Assert.Contains("quote", e.Message, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("off")] [InlineData("Off")] [InlineData("OFF")] [InlineData("on")] [InlineData("yes")] [InlineData("No")]
    public void Ac05_EveryCaseVariantIsRejectedButQuotedFormsAreStrings(string word)
    {
        Assert.Throws<ConfigException>(() => ConfigLoader.Load(Tiny(local: $"t:\n  s: {word}\n"), null));
        Assert.Equal(word, ConfigLoader.Load(Tiny(local: $"t:\n  s: \"{word}\"\n"), null).Section("t").GetString("s"));
    }

    [Fact]
    public void Ac05_TrueAndFalseAreStillBooleans()
    {
        var ok = ConfigLoader.Load(new RepoConfigSource("runtime:\n  modules:\n    spatial: false\n"), "dev");
        Assert.False(ok.Section("runtime").GetBool("modules.spatial"));
    }

    // ---- YAML reader hardening ----

    [Theory]
    [InlineData("t:\n  s: &a x\n")]                       // anchor
    [InlineData("t:\n  s: *a\n")]                         // alias
    [InlineData("t:\n  s: !!str x\n")]                    // tag
    [InlineData("t:\n  s: x\n---\nt:\n  s: y\n")]        // second document
    [InlineData("- a\n- b\n")]                            // not a mapping
    [InlineData("t:\n  ? [a, b]\n  : c\n")]              // non-scalar key
    public void YamlFeaturesWeDoNotSupportAreErrors(string text)
    {
        Assert.Throws<ConfigException>(() => ConfigLoader.Load(Tiny(local: text), null));
    }

    [Fact]
    public void VeryDeepNestingIsRejectedInsteadOfOverflowingTheStack()
    {
        var text = string.Concat(Enumerable.Repeat("[", 500)) + string.Concat(Enumerable.Repeat("]", 500));
        Assert.Throws<ConfigException>(() => ConfigLoader.Load(Tiny(local: "t:\n  list: " + text + "\n"), null));
    }

    [Fact]
    public void EmptyLocalFileIsFineAndUnambiguousNumbersResolve()
    {
        var t = ConfigLoader.Load(Tiny(local: "# nothing here\n"), null).Section("t");
        Assert.Equal(1, t.GetInt("a"));
        var n = ConfigLoader.Load(new InMemoryConfigSource(
            new[] { new ConfigDocument("n.yaml", "n:\n  i: -3\n  f: 1.5\n  s: \"007\"\n  v: 1.2.3\n  z: 0\n") },
            new Dictionary<string, string> { ["n"] = "{\"type\": \"object\"}" }), null).Section("n");
        Assert.Equal(-3, n.GetInt("i"));
        Assert.Equal(1.5, n.GetNumber("f"));
        Assert.Equal("007", n.GetString("s"));
        Assert.Equal("1.2.3", n.GetString("v"));
        Assert.Equal(0, n.GetInt("z"));
    }

    [Theory]
    [InlineData("007")] [InlineData("1_000")] [InlineData("0x1F")] [InlineData("0b101")] [InlineData("0o17")]
    [InlineData("22:00")] [InlineData("2024-01-02")] [InlineData("2024-01-02T10:00:00Z")] [InlineData(".inf")] [InlineData(".NaN")]
    [InlineData("1e3")] [InlineData("2.5e2")] [InlineData("99999999999999999999")] [InlineData("=")]
    public void AmbiguousPlainValuesMustBeQuoted(string word)
    {
        var ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(Tiny(local: $"t:\n  s: {word}\n"), null));
        Assert.Contains(ex.Errors, e => e.KeyPath == "t.s" && e.Message.Contains("quotes"));
        Assert.Equal(word, ConfigLoader.Load(Tiny(local: $"t:\n  s: '{word}'\n"), null).Section("t").GetString("s"));
    }

    [Fact]
    public void ASecretLookingKeyNeverReachesAPathOrAMessage()
    {
        var key = "api_key:sk-abcdefghijklmnopqrstuvwxyz123456";
        var ex = Fails("providers:\n  llm:\n    deepseek: {" + key + "}\n");
        Assert.All(ex.Errors, e => Assert.DoesNotContain("sk-abcdef", e.ToString()));
        Assert.DoesNotContain("sk-abcdef", ex.Message);
        Assert.Contains(ex.Errors, e => e.KeyPath == "providers.llm.deepseek.<redacted-key>");
    }

    [Fact]
    public void MergeKeysAreRejected()
    {
        var ex = Fails("runtime:\n  <<: {locale: en}\n");
        Assert.Contains(ex.Errors, e => e.KeyPath == "runtime.<<");
    }

    [Fact]
    public void ReaderLimitsKeepTheirReasonAndSyntaxErrorsDoNotEchoTheParser()
    {
        var deep = string.Concat(Enumerable.Repeat("[", 100)) + string.Concat(Enumerable.Repeat("]", 100));
        var ex = Fails("runtime:\n  modules: " + deep + "\n");
        Assert.Contains("deeper", Assert.Single(ex.Errors).Message);
        var syntax = Assert.Single(Fails("runtime: [sk-abcdefghijklmnopqrstuvwxyz123456\n").Errors);
        Assert.Equal("YAML syntax error", syntax.Message);
    }

    [Fact]
    public void NoDefaultsAtAllIsAnError()
    {
        var ex = Assert.Throws<ConfigException>(() => ConfigLoader.Load(new InMemoryConfigSource(new ConfigDocument[0], new Dictionary<string, string>()), null));
        Assert.Contains("defaults", Assert.Single(ex.Errors).Message);
    }

    [Fact]
    public void FileSourceRejectsInvalidUtf8AndReportsOnlyTheFileName()
    {
        var root = Path.Combine(Path.GetTempPath(), "spatiallife-s02-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "config", "defaults"));
            File.WriteAllBytes(Path.Combine(root, "config", "defaults", "t.yaml"), new byte[] { 0x74, 0x3A, 0x20, 0xFF, 0xFE, 0x0A });
            var source = new FileSystemConfigSource(root);
            var ex = Assert.Throws<ConfigException>(() => source.Defaults());
            var e = Assert.Single(ex.Errors);
            Assert.Equal("config/defaults/t.yaml", e.File);
            Assert.DoesNotContain(root, ex.Message);
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } }
    }

    [Fact]
    public void FileSourceTurnsReadFailuresIntoConfigErrorsWithoutPaths()
    {
        if (OperatingSystem.IsWindows()) return;     // permission bits are a Unix notion; Windows locking is covered by FileShare
        var root = Path.Combine(Path.GetTempPath(), "spatiallife-s02-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "config", "defaults"));
            var file = Path.Combine(root, "config", "defaults", "t.yaml");
            File.WriteAllText(file, "t: 1\n");
            File.SetUnixFileMode(file, UnixFileMode.None);
            if (Environment.UserName == "root") return;
            var ex = Assert.Throws<ConfigException>(() => new FileSystemConfigSource(root).Defaults());
            Assert.DoesNotContain(root, ex.Message);
            Assert.Contains("UnauthorizedAccessException", ex.Message);
            File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        finally { try { Directory.Delete(root, true); } catch (Exception) { } }
    }

    // ---- shared invalid samples: C# and scripts/check_config.py --fixtures must agree ----

    public static IEnumerable<object[]> FixtureNames() =>
        Directory.GetFiles(Repo.ConfigFixtures, "*.yaml").Select(f => new object[] { Path.GetFileNameWithoutExtension(f) });

    [Theory]
    [MemberData(nameof(FixtureNames))]
    public void SharedFixtures_ReportExactlyTheExpectedKeyPaths(string name)
    {
        var text = File.ReadAllText(Path.Combine(Repo.ConfigFixtures, name + ".yaml"));
        var expect = JObject.Parse(File.ReadAllText(Path.Combine(Repo.ConfigFixtures, name + ".expect.json")))["errors"]!
            .Select(t => (string)t!).OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var ex = Fails(text);
        var got = ex.Errors.Select(e => e.KeyPath).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.Equal(expect, got);
    }

    [Fact]
    public void SharedFixtures_ExistForEveryExpectFile()
    {
        var yaml = Directory.GetFiles(Repo.ConfigFixtures, "*.yaml").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToArray();
        var expect = Directory.GetFiles(Repo.ConfigFixtures, "*.expect.json").Select(f => Path.GetFileName(f)![..^".expect.json".Length]).OrderBy(x => x).ToArray();
        Assert.Equal(yaml, expect);
        Assert.NotEmpty(yaml);
    }
}
