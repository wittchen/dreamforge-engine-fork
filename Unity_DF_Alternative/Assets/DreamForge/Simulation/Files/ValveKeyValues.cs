// SPDX-License-Identifier: GPL-3.0-only
// Valve's KeyValues text, the format of Steam's libraryfolders.vdf and appmanifest_<id>.acf (docs/first-time-setup.md).
using System;
using System.Collections.Generic;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// Reads Valve's KeyValues text: pairs of a quoted (or bare) key and either a quoted value or a block in braces,
    /// "//" comments, the escapes \\ \" \n \t, and "[$WIN32]"-style conditions after a value, which are skipped. A block
    /// is a map whose keys ignore case; a value is a string or such a map. The text is untrusted: broken text throws
    /// <see cref="FormatException"/>.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "reads Steam's library files to find a game; the original knows no Steam")]
    public static class ValveKeyValues
    {
        const int MaxDepth = 32;

        /// <summary>The pairs of <paramref name="text"/>; a later pair with the same key replaces an earlier one.</summary>
        public static Dictionary<string, object> Parse(string text)
        {
            int pos = 0;
            var map = Block(text, ref pos, 0);
            if (Token(text, ref pos, out _) != TokenKind.End) throw new FormatException("text after the last block");
            return map;
        }

        /// <summary>The string value of <paramref name="key"/> in <paramref name="map"/>, or null when there is none or it is a block.</summary>
        public static string Text(Dictionary<string, object> map, string key) =>
            map != null && map.TryGetValue(key, out object v) ? v as string : null;

        /// <summary>The block under <paramref name="key"/> in <paramref name="map"/>, or null when there is none or it is a string.</summary>
        public static Dictionary<string, object> Section(Dictionary<string, object> map, string key) =>
            map != null && map.TryGetValue(key, out object v) ? v as Dictionary<string, object> : null;

        enum TokenKind { End, Open, Close, Text, Condition }

        // Pairs until a closing brace (depth > 0) or the end of the text (depth 0).
        static Dictionary<string, object> Block(string text, ref int pos, int depth)
        {
            if (depth > MaxDepth) throw new FormatException($"blocks nested deeper than {MaxDepth}");
            var map = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            while (true)
            {
                int start = pos;
                var kind = Token(text, ref pos, out string key);
                if (kind == TokenKind.Condition) continue;
                if (kind == TokenKind.End)
                {
                    if (depth > 0) throw new FormatException("a block is not closed");
                    return map;
                }
                if (kind == TokenKind.Close)
                {
                    if (depth == 0) throw new FormatException($"a closing brace without a block at {start}");
                    return map;
                }
                if (kind != TokenKind.Text) throw new FormatException($"a key expected at {start}");
                var valueKind = Token(text, ref pos, out string value);
                if (valueKind == TokenKind.Text) map[key] = value;
                else if (valueKind == TokenKind.Open) map[key] = Block(text, ref pos, depth + 1);
                else throw new FormatException($"no value for \"{key}\"");
            }
        }

        static TokenKind Token(string text, ref int pos, out string value)
        {
            value = null;
            while (pos < text.Length)
            {
                char c = text[pos];
                if (char.IsWhiteSpace(c) || c == '\uFEFF') { pos++; continue; }
                if (c == '/' && pos + 1 < text.Length && text[pos + 1] == '/')
                {
                    while (pos < text.Length && text[pos] != '\n') pos++;
                    continue;
                }
                break;
            }
            if (pos >= text.Length) return TokenKind.End;
            char first = text[pos];
            if (first == '{') { pos++; return TokenKind.Open; }
            if (first == '}') { pos++; return TokenKind.Close; }
            if (first == '[')
            {
                int close = text.IndexOf(']', pos);
                if (close < 0) throw new FormatException("a condition is not closed");
                pos = close + 1;
                return TokenKind.Condition;
            }
            var sb = new StringBuilder();
            if (first == '"')
            {
                pos++;
                while (true)
                {
                    if (pos >= text.Length) throw new FormatException("a quoted string is not closed");
                    char c = text[pos++];
                    if (c == '"') break;
                    if (c == '\\' && pos < text.Length)
                    {
                        char e = text[pos++];
                        sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == '\\' || e == '"' ? e : '\\');
                        if (e != 'n' && e != 't' && e != '\\' && e != '"') sb.Append(e);
                        continue;
                    }
                    sb.Append(c);
                }
            }
            else
            {
                while (pos < text.Length && !char.IsWhiteSpace(text[pos]) && text[pos] != '{' && text[pos] != '}' && text[pos] != '"')
                    sb.Append(text[pos++]);
            }
            value = sb.ToString();
            return TokenKind.Text;
        }
    }
}
