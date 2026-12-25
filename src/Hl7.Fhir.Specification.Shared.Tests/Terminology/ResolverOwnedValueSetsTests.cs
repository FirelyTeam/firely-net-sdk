using FluentAssertions;
using Hl7.Fhir.Model;
using Hl7.Fhir.Rest;
using Hl7.Fhir.Specification.Source;
using Hl7.Fhir.Specification.Terminology;
using Hl7.Fhir.Specification.Tests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using Tasks = System.Threading.Tasks;

namespace Hl7.Fhir.Specification.Shared.Tests.Terminology
{
    /// <summary>
    /// The value sets that <see cref="ValueSetExpander"/> gets from its resolver belong to that resolver, which may hand the
    /// same instances to others. These tests check that the expander does not change them, and that it only sets the
    /// expansion of its own argument, once and complete.
    /// </summary>
    [TestClass]
    public class ResolverOwnedValueSetsTests
    {
        private const string SYSTEM = "http://example.org/fhir/CodeSystem/cs";
        private const string OUTER = "http://example.org/fhir/ValueSet/outer";
        private const string INNER = "http://example.org/fhir/ValueSet/inner";
        private const string LEAF = "http://example.org/fhir/ValueSet/leaf";

        // Returns the same instances on every call, like a cache, and records the PropertyChanged events they raise.
        private class RetainingResolver : IAsyncResourceResolver
        {
            private readonly InMemoryResourceResolver _resolver;
            private readonly List<(ValueSet valueSet, ValueSet original)> _retained;
            private readonly List<string> _changes = [];

            public RetainingResolver(params ValueSet[] valueSets)
            {
                _resolver = new InMemoryResourceResolver(valueSets);
                _retained = valueSets.Select(vs => (vs, (ValueSet)vs.DeepCopy())).ToList();

                foreach (var vs in valueSets)
                {
                    vs.PropertyChanged += (_, e) => _changes.Add($"{vs.Url}: {e.PropertyName}");
                    if (vs.Expansion is null) continue;

                    vs.Expansion.PropertyChanged += (_, e) => _changes.Add($"{vs.Url}: Expansion.{e.PropertyName}");
                    foreach (var entry in allEntries(vs.Expansion.Contains))
                        entry.PropertyChanged += (_, e) => _changes.Add($"{vs.Url}: {entry.Code}.{e.PropertyName}");
                }
            }

            public Action<string> OnResolve { get; set; }

            public List<string> Resolved { get; } = [];

            public Tasks.Task<Resource> ResolveByCanonicalUriAsync(string uri)
            {
                Resolved.Add(uri);
                OnResolve?.Invoke(uri);
                return _resolver.ResolveByCanonicalUriAsync(uri);
            }

            public Tasks.Task<Resource> ResolveByUriAsync(string uri) => _resolver.ResolveByUriAsync(uri);

            public void ShouldBeUnchanged()
            {
                _changes.Should().BeEmpty();
                foreach (var (valueSet, original) in _retained)
                {
                    valueSet.HasExpansion.Should().Be(original.HasExpansion);
                    valueSet.IsExactly(original).Should().BeTrue($"{valueSet.Url} belongs to the resolver");
                }
            }

            private static IEnumerable<ValueSet.ContainsComponent> allEntries(IEnumerable<ValueSet.ContainsComponent> contains) =>
                contains.SelectMany(c => allEntries(c.Contains).Prepend(c));
        }

        private static ValueSet valueSet(string url, string version = null) => new() { Url = url, Version = version, Status = PublicationStatus.Active };

        private static ValueSet importer(string url, params string[] canonicals) => importerWithVersion(url, null, canonicals);

        private static ValueSet importerWithVersion(string url, string version, params string[] canonicals) =>
            valueSet(url, version).Includes(i => i.ValueSets(canonicals));

        private static ValueSet expanded(ValueSet vs, params ValueSet.ContainsComponent[] entries)
        {
            vs.Expansion = new ValueSet.ExpansionComponent { Contains = [.. entries] };
            return vs;
        }

        private static ValueSet.ContainsComponent entry(string code, params ValueSet.ContainsComponent[] children) =>
            new() { System = SYSTEM, Code = code, Contains = [.. children] };

        private static ValueSetExpander expander(IAsyncResourceResolver resolver) => new(new ValueSetExpanderSettings { ValueSetSource = resolver });

        private static ExpandParameters withDesignations() => new() { IncludeDesignations = new FhirBoolean(true) };

        // Nested entries are shown between parentheses, e.g. "A(B C)".
        private static string show(IEnumerable<ValueSet.ContainsComponent> contains) =>
            string.Join(" ", contains.Select(c => c.Contains.Any() ? $"{c.Code}({show(c.Contains)})" : c.Code));

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Tasks.Task AnImportWithoutAnExpansionIsNotChanged(bool designations)
        {
            var inner = importer(INNER, LEAF).Includes(i => i.System(SYSTEM).Concepts("C"));
            var resolver = new RetainingResolver(inner, expanded(valueSet(LEAF), entry("A", entry("B"))));

            // The resolver returns the same instances for both calls, so the first one must not influence the second.
            for (var i = 0; i < 2; i++)
            {
                var outer = importer(OUTER, INNER);
                await expander(resolver).ExpandAsync(outer, designations ? withDesignations() : new ExpandParameters());

                show(outer.Expansion.Contains).Should().Be("A(B) C");
                outer.Expansion.Total.Should().Be(3);
                inner.HasExpansion.Should().BeFalse();
                resolver.ShouldBeUnchanged();
            }
        }

        [TestMethod]
        public async Tasks.Task AFailingNestedImportChangesNothing()
        {
            // The first include of inner succeeds, the second cannot be resolved.
            var inner = importer(INNER, LEAF).Includes(i => i.ValueSets("http://example.org/fhir/ValueSet/unknown"));
            var resolver = new RetainingResolver(inner, expanded(valueSet(LEAF), entry("A")));
            var outer = importer(OUTER, LEAF).Includes(i => i.ValueSets(INNER));

            var act = () => expander(resolver).ExpandAsync(outer);

            await act.Should().ThrowAsync<ValueSetUnknownException>();
            outer.HasExpansion.Should().BeFalse();
            resolver.ShouldBeUnchanged();
        }

        [TestMethod]
        public async Tasks.Task ExcludingANestedCodeDoesNotChangeTheImport()
        {
            var inner = expanded(valueSet(INNER), entry("A", entry("B", entry("C"), entry("D"))), entry("E"));
            var resolver = new RetainingResolver(inner);

            var outer = importer(OUTER, INNER).Excludes(e => e.System(SYSTEM).Concepts("C"));
            await expander(resolver).ExpandAsync(outer);

            show(outer.Expansion.Contains).Should().Be("A(B(D)) E");
            outer.Expansion.Total.Should().Be(4);
            show(inner.Expansion.Contains).Should().Be("A(B(C D)) E");
            resolver.ShouldBeUnchanged();
        }

        [TestMethod]
        public async Tasks.Task ExcludingANestedCodeThroughAValueSetDoesNotChangeEitherImport()
        {
            var inner = expanded(valueSet(INNER), entry("A", entry("B", entry("C"), entry("D"))));
            var leaf = expanded(valueSet(LEAF), entry("B", entry("C")));
            var resolver = new RetainingResolver(inner, leaf);

            var outer = importer(OUTER, INNER).Excludes(e => e.ValueSets(LEAF));
            await expander(resolver).ExpandAsync(outer);

            show(outer.Expansion.Contains).Should().Be("A(D)");
            resolver.ShouldBeUnchanged();
        }

        [TestMethod]
        public async Tasks.Task AnExcludeOnOneUseOfAnImportDoesNotAffectTheOtherUse()
        {
            // The shared value set is used by outer, and by inner, which excludes a nested code from it. It has no expansion,
            // so this call expands it.
            const string shared = "http://example.org/fhir/ValueSet/shared";
            var resolver = new RetainingResolver(
                importer(INNER, shared).Excludes(e => e.System(SYSTEM).Concepts("B")),
                importer(shared, LEAF),
                expanded(valueSet(LEAF), entry("A", entry("B"))));

            var outer = importer(OUTER, INNER).Includes(i => i.ValueSets(shared));
            await expander(resolver).ExpandAsync(outer);

            show(outer.Expansion.Contains).Should().Be("A A(B)");
            resolver.Resolved.Count(uri => uri == LEAF).Should().Be(1, "an import is expanded once per call");
            resolver.ShouldBeUnchanged();
        }

        [TestMethod]
        public async Tasks.Task TheExpansionIsSetOnceWhenItIsComplete()
        {
            var resolver = new RetainingResolver(importer(INNER, LEAF), expanded(valueSet(LEAF), entry("A")));
            var outer = valueSet(OUTER).Includes(i => i.System(SYSTEM).Concepts("X")).Includes(i => i.ValueSets(INNER));

            var visible = new List<ValueSet.ExpansionComponent>();
            resolver.OnResolve = _ => visible.Add(outer.Expansion);
            var assigned = new List<string>();
            outer.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(ValueSet.Expansion)) assigned.Add(show(outer.Expansion.Contains));
            };

            await expander(resolver).ExpandAsync(outer);

            visible.Should().HaveCount(2).And.OnlyContain(e => e == null, "no partial expansion may be visible");
            assigned.Should().Equal("X A");
        }

        [TestMethod]
        public async Tasks.Task AFailedExpansionKeepsTheExistingExpansion()
        {
            var outer = expanded(importer(OUTER, "http://example.org/fhir/ValueSet/unknown"), entry("A"));
            var existing = outer.Expansion;
            var changes = new List<string>();
            outer.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

            var act = () => expander(new RetainingResolver()).ExpandAsync(outer);

            await act.Should().ThrowAsync<ValueSetUnknownException>();
            outer.Expansion.Should().BeSameAs(existing);
            show(outer.Expansion.Contains).Should().Be("A");
            changes.Should().BeEmpty();
        }

        [TestMethod]
        public async Tasks.Task AVersionedCycleIsReported()
        {
            var outer = importerWithVersion(OUTER, "1", INNER + "|1");
            var resolver = new RetainingResolver(outer, importerWithVersion(INNER, "1", OUTER + "|1"));

            var act = () => expander(resolver).ExpandAsync(outer);

            await act.Should().ThrowAsync<TerminologyServiceException>().WithMessage("*cycling dependency*");
            resolver.ShouldBeUnchanged();
        }

        // Without a cycle check this overflows the stack, which ends the test process.
        [TestMethod]
        public async Tasks.Task AVersionedCycleWithDesignationsIsReported()
        {
            var outer = importerWithVersion(OUTER, "1", INNER + "|1");
            var resolver = new RetainingResolver(outer, importerWithVersion(INNER, "1", OUTER + "|1"));

            var act = () => expander(resolver).ExpandAsync(outer, withDesignations());

            await act.Should().ThrowAsync<TerminologyServiceException>().WithMessage("*cycling dependency*");
            resolver.ShouldBeUnchanged();
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Tasks.Task ACycleBackToAnExpandedValueSetIsReported(bool expandACopy)
        {
            // The stored expansion of outer must not be used to expand outer itself.
            var retained = expanded(importerWithVersion(OUTER, "1", INNER + "|1"), entry("OLD"));
            var resolver = new RetainingResolver(retained, importerWithVersion(INNER, "1", OUTER + "|1"));
            var outer = expandACopy ? (ValueSet)retained.DeepCopy() : retained;

            var act = () => expander(resolver).ExpandAsync(outer);

            await act.Should().ThrowAsync<TerminologyServiceException>().WithMessage("*cycling dependency*");
            show(outer.Expansion.Contains).Should().Be("OLD");
            resolver.ShouldBeUnchanged();
        }

        [TestMethod]
        public async Tasks.Task AValueSetCanImportAnotherVersionOfItself()
        {
            var previous = valueSet(OUTER, "1").Includes(i => i.System(SYSTEM).Concepts("A"));
            var resolver = new RetainingResolver(previous);
            var outer = importerWithVersion(OUTER, "2", OUTER + "|1").Includes(i => i.System(SYSTEM).Concepts("B"));

            await expander(resolver).ExpandAsync(outer);

            show(outer.Expansion.Contains).Should().Be("A B");
            resolver.ShouldBeUnchanged();
        }
    }
}
