// SPDX-License-Identifier: GPL-3.0-only
// Marks where code comes from, so a test can list what is ported and what is not original (docs/architecture.md, "Provenance").
using System;

namespace DreamForge.Core
{
    /// <summary>
    /// The member is ported from an original program or from revenloft-re. <see cref="Source"/> is a source id
    /// whose exact file or commit is pinned in DreamForge.Games (PortSources). <see cref="Symbol"/> is the function
    /// name there, or the address ("0x000495dc") in a source that is a program; <see cref="File"/> the source file, if
    /// the source has any.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true, Inherited = false)]
    public sealed class PortedFromAttribute : Attribute
    {
        public string Source { get; }
        public string File { get; }
        public string Symbol { get; }

        public PortedFromAttribute(string source, string symbol)
        {
            Source = source;
            Symbol = symbol;
        }

        public PortedFromAttribute(string source, string file, string symbol)
        {
            Source = source;
            File = file;
            Symbol = symbol;
        }
    }

    /// <summary>How behaviour that is not ported was arrived at.</summary>
    public enum NotOriginalKind
    {
        /// <summary>Seen in the original game running in DOSBox.</summary>
        Observed,
        /// <summary>Worked out from the game data or published rules, not traced in the program.</summary>
        Inferred,
        /// <summary>A stand-in until the original is ported.</summary>
        Placeholder,
        /// <summary>Not in the original at all: an engine addition such as Steam presence or choosing the game at start.</summary>
        Addition,
    }

    /// <summary>
    /// Default behaviour that is not ported from the original, or an engine addition the original never had. A system's
    /// original variant is complete when no member of it carries this attribute with a kind other than Addition.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true, Inherited = false)]
    public sealed class NotOriginalAttribute : Attribute
    {
        public NotOriginalKind Kind { get; }
        public string Reason { get; }

        public NotOriginalAttribute(NotOriginalKind kind, string reason)
        {
            Kind = kind;
            Reason = reason;
        }
    }

    /// <summary>
    /// A known bug of the original that the port fixes rather than rebuilds. <see cref="Id"/> is the entry in
    /// revenloft-re's docs/refactor/original-bugs.md (for example "B180"), <see cref="Original"/> what the original did,
    /// <see cref="Now"/> what holds in the port, <see cref="Where"/> file and line in revenloft-re. In a long method a
    /// comment "// B180: ..." also marks the line.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true, Inherited = false)]
    public sealed class OriginalBugAttribute : Attribute
    {
        public string Id { get; }
        public string Original { get; }
        public string Now { get; }
        public string Where { get; }

        public OriginalBugAttribute(string id, string original, string now, string where)
        {
            Id = id;
            Original = original;
            Now = now;
            Where = where;
        }
    }

    /// <summary>
    /// A known bug of the original that the port keeps on purpose, for now. <see cref="Decision"/> says who decided
    /// and when (for example "Thomas, 10.12.2026: zunächst original, später prüfen"), <see cref="Where"/> is file and
    /// line in revenloft-re.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = true, Inherited = false)]
    public sealed class OriginalBugKeptAttribute : Attribute
    {
        public string Id { get; }
        public string Decision { get; }
        public string Where { get; }

        public OriginalBugKeptAttribute(string id, string decision, string where)
        {
            Id = id;
            Decision = decision;
            Where = where;
        }
    }
}
