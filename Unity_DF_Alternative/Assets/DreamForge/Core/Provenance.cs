// SPDX-License-Identifier: GPL-3.0-only
// Marks where code comes from, so a test can list what is ported and what is not original (docs/architecture.md, "Provenance").
using System;

namespace DreamForge.Core
{
    /// <summary>
    /// The member is ported from an original program or from revenloft-re. <see cref="Source"/> is a source id
    /// whose exact file or commit is pinned by checksum in DreamForge.Games (for example "strahd-code2" or
    /// "revenloft-re"). <see cref="Symbol"/> is the address or function name there; <see cref="File"/> the source
    /// file for revenloft-re.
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
}
