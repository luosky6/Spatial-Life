using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SpatialLife.Abstractions.Runtime;
using SpatialLife.Abstractions.Secrets;
using SpatialLife.Infrastructure.Observability;
using SpatialLife.Infrastructure.Secrets;
using SpatialLife.Providers.Mock;
using Xunit;

namespace SpatialLife.Runtime.Tests;

/// <summary>S02-AC-06 (secret store) and the redaction half of S02-AC-08 (no secret value in logs or exception text).</summary>
public class SecretTests
{
    private const string Value = "TOPSECRET-7f3a9c1d-do-not-log";

    private static SecretRef Ref(string text) => SecretRef.TryParse(text, out var r) ? r : throw new InvalidOperationException(text);

    private static EnvironmentSecretStore Env(params (string name, string? value)[] vars)
    {
        var map = vars.ToDictionary(v => v.name, v => v.value);
        return new EnvironmentSecretStore(name => map.TryGetValue(name, out var v) ? v : null);
    }

    // ---- AC-06 ----

    [Fact]
    public void Ac06_VariableNameFollowsThePlan()
    {
        Assert.Equal("SPATIALLIFE_SECRET_DEEPSEEK_API_KEY", EnvironmentSecretStore.VariableName(Ref("secret://deepseek/api_key")));
        Assert.Equal("SPATIALLIFE_SECRET_MY_PROV_API_KEY_2", EnvironmentSecretStore.VariableName(Ref("secret://my.prov/api-key.2")));
    }

    [Fact]
    public void Ac06_SetVariableIsResolved()
    {
        var store = Env(("SPATIALLIFE_SECRET_DEEPSEEK_API_KEY", Value));
        Assert.True(store.TryResolve(Ref("secret://deepseek/api_key"), out var v));
        Assert.Equal(Value, v);
        Assert.Equal(Value, store.Resolve(Ref("secret://deepseek/api_key")));
    }

    [Fact]
    public void Ac06_UnsetOrEmptyVariableIsUnavailableAndTheMessageHasOnlyTheReference()
    {
        var store = Env(("SPATIALLIFE_SECRET_OTHER_KEY", ""));
        Assert.False(store.TryResolve(Ref("secret://deepseek/api_key"), out _));
        Assert.False(store.TryResolve(Ref("secret://other/key"), out _));          // empty counts as unset
        var ex = Assert.Throws<SecretUnavailableException>(() => store.Resolve(Ref("secret://deepseek/api_key")));
        Assert.Equal(Ref("secret://deepseek/api_key"), ex.Reference);
        Assert.Contains("secret://deepseek/api_key", ex.Message);
        Assert.DoesNotContain("SPATIALLIFE_SECRET", ex.Message);
    }

    [Theory]
    [InlineData("secret://onlygroup")]
    [InlineData("secret:///name")]
    [InlineData("secret://Group/name")]
    [InlineData("secret://g/na me")]
    [InlineData("http://g/n")]
    [InlineData("")]
    public void Ac06_MalformedReferenceIsRejectedWithoutEchoingTheText(string text)
    {
        var store = Env();
        var ex = Assert.Throws<ArgumentException>(() => store.Resolve(text));
        if (text.Length > 0) Assert.DoesNotContain(text, ex.Message);
    }

    [Fact]
    public void Ac06_TheDefaultReferenceIsRejected()
    {
        Assert.Throws<ArgumentException>(() => Env().TryResolve(default, out _));
    }

    [Fact]
    public void Ac06_ReadsTheRealProcessEnvironmentWhenNoLookupIsGiven()
    {
        var name = EnvironmentSecretStore.VariableName(Ref("secret://s02test/real_env"));
        Environment.SetEnvironmentVariable(name, Value);
        try
        {
            Assert.True(new EnvironmentSecretStore().TryResolve(Ref("secret://s02test/real_env"), out var v));
            Assert.Equal(Value, v);
        }
        finally { Environment.SetEnvironmentVariable(name, null); }
    }

    // Two different references that would read the same variable: '.', '-' and '_' all map to '_' and the
    // group/name separator is also '_', so the mapping is not injective. The store refuses instead of guessing.
    [Theory]
    [InlineData("secret://a.b/c", "secret://a-b/c")]
    [InlineData("secret://a_b/c", "secret://a/b_c")]
    [InlineData("secret://a/b-c", "secret://a/b.c")]
    public void Ac06_DifferentReferencesMappingToOneVariableAreAnError(string first, string second)
    {
        Assert.Equal(EnvironmentSecretStore.VariableName(Ref(first)), EnvironmentSecretStore.VariableName(Ref(second)));
        var store = Env();
        store.TryResolve(Ref(first), out _);
        var ex = Assert.Throws<InvalidOperationException>(() => store.TryResolve(Ref(second), out _));
        Assert.Contains(first, ex.Message);
        Assert.Contains(second, ex.Message);
        // the same reference twice is fine
        store.TryResolve(Ref(first), out _);
    }

    [Fact]
    public void Ac06_CollisionsCanBeCheckedUpFront()
    {
        var refs = new[] { Ref("secret://a.b/c"), Ref("secret://a-b/c"), Ref("secret://a/x"), Ref("secret://a/x") };
        var collisions = EnvironmentSecretStore.FindCollisions(refs);
        var c = Assert.Single(collisions);
        Assert.Equal("SPATIALLIFE_SECRET_A_B_C", c.VariableName);
        Assert.Equal(2, c.References.Count);
        Assert.Empty(EnvironmentSecretStore.FindCollisions(new[] { Ref("secret://a/x"), Ref("secret://a/x"), Ref("secret://a/y") }));
    }

    [Fact]
    public void Ac06_InMemoryStoreResolvesWhatItWasGiven()
    {
        var store = new InMemorySecretStore();
        store.Set(Ref("secret://deepseek/api_key"), Value);
        Assert.True(store.TryResolve(Ref("secret://deepseek/api_key"), out var v));
        Assert.Equal(Value, v);
        Assert.False(store.TryResolve(Ref("secret://deepseek/other"), out _));
        Assert.DoesNotContain(Value, store.ToString());
    }

    // ---- AC-08 (redaction part) ----

    private sealed class Capture
    {
        public readonly StringBuilder Text = new();
        public void Line(string s) => Text.AppendLine(s);
    }

    [Fact]
    public void Ac08_RedactorReplacesEveryOccurrenceLongestFirst()
    {
        var r = new SecretRedactor();
        r.Add("abcd1234");
        r.Add("abcd1234-extended");
        r.Add("");
        var text = r.Redact("x abcd1234-extended y abcd1234 z abcd1234");
        Assert.DoesNotContain("abcd1234", text);
        Assert.Contains("x " + SecretRedactor.Mask + " y " + SecretRedactor.Mask + " z " + SecretRedactor.Mask, text);
        Assert.Equal("plain text", r.Redact("plain text"));
    }

    [Fact]
    public void Ac08_OverlappingValuesAreFullyMaskedWhateverTheirOrder()
    {
        var r = new SecretRedactor();
        r.Add("abcdef12");
        r.Add("def12345");
        var text = r.Redact("x abcdef12345 y");              // the two values overlap inside the text
        Assert.Equal("x " + SecretRedactor.Mask + " y", text);
        Assert.DoesNotContain("12345", text);
    }

    [Fact]
    public void Ac08_ShortSecretsAreStillRedactedAndResolvingOneWarnsWithTheReferenceOnly()
    {
        var redactor = new SecretRedactor();
        var inner = new InMemorySecretStore();
        inner.Set(Ref("secret://p/short"), "pw1234");
        var log = new RecordingLog();
        var store = new RedactingSecretStore(inner, redactor, log);
        store.TryResolve(Ref("secret://p/short"), out _);
        Assert.Equal("login " + SecretRedactor.Mask, redactor.Redact("login pw1234"));
        var warn = Assert.Single(log.Entries, e => e.Level == LogLevel.Warn);
        Assert.Contains("secret://p/short", warn.Message);
        Assert.DoesNotContain("pw1234", warn.Message);
    }

    [Fact]
    public void Ac08_ResolvedValuesAreRegisteredAutomatically()
    {
        var redactor = new SecretRedactor();
        var inner = new InMemorySecretStore();
        inner.Set(Ref("secret://p/k"), Value);
        var store = new RedactingSecretStore(inner, redactor);
        Assert.Contains(Value, redactor.Redact("before resolve " + Value));        // not yet resolved, so not yet known
        store.TryResolve(Ref("secret://p/k"), out var v);
        Assert.Equal(Value, v);                                                   // the caller still gets the real value
        Assert.DoesNotContain(Value, redactor.Redact("after resolve " + Value));
    }

    [Fact]
    public void Ac08_LogRedactsMessageCategoryAndEveryExceptionLayer()
    {
        var redactor = new SecretRedactor();
        redactor.Add(Value);
        var cap = new Capture();
        var log = new Log(LogLevel.Trace, cap.Line, new ManualClock(), redactor);

        var inner = new InvalidOperationException("inner has " + Value);
        var outer = new Exception("outer has " + Value, inner);
        outer.Data["token"] = Value;
        try { throw outer; } catch (Exception e) { outer = e; }
        log.Write(LogLevel.Error, "cat-" + Value, "message " + Value, outer);
        log.Write(LogLevel.Warn, "c", "agg", new AggregateException("agg " + Value, new Exception("x " + Value)));

        var text = cap.Text.ToString();
        Assert.DoesNotContain(Value, text);
        Assert.Contains("message " + SecretRedactor.Mask, text);
        Assert.Contains("inner has", text);                                       // the rest of the text is kept
    }

    [Fact]
    public void Ac08_LogFiltersByLevelAndNeverThrows()
    {
        var cap = new Capture();
        var log = new Log(LogLevel.Info, cap.Line, new ManualClock(), null);
        Assert.False(log.IsEnabled(LogLevel.Debug));
        Assert.True(log.IsEnabled(LogLevel.Warn));
        log.Write(LogLevel.Debug, "c", "hidden");
        log.Write(LogLevel.Info, "c", "shown");
        Assert.DoesNotContain("hidden", cap.Text.ToString());
        Assert.Contains("shown", cap.Text.ToString());

        var broken = new Log(LogLevel.Trace, _ => throw new InvalidOperationException("sink down"), new ManualClock(), null);
        broken.Write(LogLevel.Error, "c", "m");                                    // must not throw
    }

    [Fact]
    public void Ac08_SecretsDoNotAppearInToStringOfSecretTypes()
    {
        var ex = new SecretUnavailableException(Ref("secret://a/b"));
        Assert.DoesNotContain(Value, ex.ToString());
        var recording = new RecordingLog();
        recording.Write(LogLevel.Info, "c", "m");
        Assert.Single(recording.Entries);
    }
}
