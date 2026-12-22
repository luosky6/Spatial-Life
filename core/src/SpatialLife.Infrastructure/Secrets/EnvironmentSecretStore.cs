using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;
using SpatialLife.Abstractions.Secrets;

namespace SpatialLife.Infrastructure.Secrets
{
    /// <summary>A set of different references that would all read the same environment variable.</summary>
    public sealed class SecretCollision
    {
        public SecretCollision(string variableName, IReadOnlyList<SecretRef> references)
        {
            VariableName = variableName;
            References = references;
        }

        public string VariableName { get; }

        public IReadOnlyList<SecretRef> References { get; }
    }

    /// <summary>
    /// Resolves <c>secret://group/name</c> from the environment variable <c>SPATIALLIFE_SECRET_&lt;GROUP&gt;_&lt;NAME&gt;</c>
    /// (development and CI; S02-Q6). Upper-cases letters; '.', '-' and '_' all become '_'. An unset or empty variable is
    /// "unavailable" (Windows cannot tell an empty variable from an unset one, so both behave alike).
    /// <para>
    /// The mapping is not injective (<c>a.b/c</c>, <c>a-b/c</c>, <c>a_b/c</c> and <c>a/b_c</c> all give <c>A_B_C</c>) because
    /// the group/name separator is also '_'. Rather than guess, the store throws <see cref="InvalidOperationException"/>
    /// when a second, different reference maps to a variable name it has already served; hosts can also check all
    /// references up front with <see cref="FindCollisions"/>. Exception messages contain references and variable names, never values.
    /// </para>
    /// </summary>
    public sealed class EnvironmentSecretStore : ISecretStore
    {
        public const string Prefix = "SPATIALLIFE_SECRET_";

        private readonly Func<string, string?> _getVariable;
        private readonly object _gate = new object();
        private readonly Dictionary<string, SecretRef> _seen = new Dictionary<string, SecretRef>(StringComparer.Ordinal);

        /// <param name="getVariable">Environment lookup; null reads the process environment.</param>
        public EnvironmentSecretStore(Func<string, string?>? getVariable = null)
        {
            _getVariable = getVariable ?? Environment.GetEnvironmentVariable;
        }

        public static string VariableName(SecretRef reference)
        {
            if (!reference.IsValid) throw new ArgumentException("reference must be valid", nameof(reference));
            var sb = new StringBuilder(Prefix, Prefix.Length + reference.Group.Length + reference.Name.Length + 1);
            Append(sb, reference.Group);
            sb.Append('_');
            Append(sb, reference.Name);
            return sb.ToString();
        }

        /// <summary>Groups of two or more different references that map to one variable name (duplicates of the same reference are ignored).</summary>
        public static IReadOnlyList<SecretCollision> FindCollisions(IEnumerable<SecretRef> references)
        {
            if (references == null) throw new ArgumentNullException(nameof(references));
            return references
                .Distinct()
                .GroupBy(VariableName, StringComparer.Ordinal)
                .Where(g => g.Count() > 1)
                .Select(g => new SecretCollision(g.Key, g.ToList()))
                .ToList();
        }

        public bool TryResolve(SecretRef reference, [MaybeNullWhen(false)] out string value)
        {
            var name = VariableName(reference);
            lock (_gate)
            {
                if (_seen.TryGetValue(name, out var first))
                {
                    if (first != reference)
                        throw new InvalidOperationException("secret references " + first + " and " + reference + " both map to environment variable " + name + "; rename one of them");
                }
                else
                {
                    _seen[name] = reference;
                }
            }

            var text = _getVariable(name);
            if (string.IsNullOrEmpty(text))
            {
                value = null;
                return false;
            }

            value = text;
            return true;
        }

        public override string ToString() => nameof(EnvironmentSecretStore);

        private static void Append(StringBuilder sb, string part)
        {
            foreach (var c in part)
            {
                if (c >= 'a' && c <= 'z') sb.Append((char)(c - 'a' + 'A'));
                else if (c == '.' || c == '-') sb.Append('_');
                else sb.Append(c);   // validated by SecretRef: digits and '_'
            }
        }
    }
}
