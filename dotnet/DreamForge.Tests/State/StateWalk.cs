// SPDX-License-Identifier: GPL-3.0-only
// Walks everything that hangs on an object by reflection, private fields too, for the comparison of a game loaded into a
// used one with the same loaded into a fresh one (LoadedStateTests). A field added later is walked without a change here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace DreamForge.Tests.State
{
    /// <summary>
    /// The values that hang on an object, each under its path ("Motion.Velocity[0]"). An object met again is given as the
    /// path it was met at first, so the same things have to hang together, not only look alike.
    /// </summary>
    sealed class StateWalk
    {
        const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        /// <summary>An array of plain values longer than this is a buffer: one value under one path.</summary>
        const int Buffer = 32;

        /// <summary>By path what stands there, as text.</summary>
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>();
        /// <summary>By object the path it was met at.</summary>
        public readonly Dictionary<object, string> Met = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        readonly List<Action> changes = new List<Action>();
        readonly Func<string, bool> leftOut, leftAlone;
        readonly Dictionary<object, string> shared;

        /// <summary>
        /// Walks <paramref name="root"/>, but for the paths <paramref name="leftOut"/> says. <see cref="ChangeAll"/> leaves alone
        /// those of <paramref name="leftAlone"/>. Of <paramref name="shared"/>, the things that are the program's and not this
        /// object's (another walk's <see cref="Met"/>), only the name is taken.
        /// </summary>
        public StateWalk(object root, Func<string, bool> leftOut = null, Func<string, bool> leftAlone = null, Dictionary<object, string> shared = null)
        {
            this.leftOut = leftOut ?? (_ => false);
            this.leftAlone = leftAlone ?? (_ => false);
            this.shared = shared ?? new Dictionary<object, string>();
            Visit("", root.GetType(), root, null);
        }

        /// <summary>
        /// Gives everything walked another value than it had: numbers and texts another one, a list one element more, an
        /// empty reference or one to the program's something new where a thing without arguments can be made. Functions stay.
        /// </summary>
        public void ChangeAll()
        {
            foreach (var change in changes) change();
        }

        static bool IsValue(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string);

        void Visit(string path, Type declared, object value, Action<object> set)
        {
            if (leftOut(path)) return;
            if (leftAlone(path))
            {
                int before = changes.Count;
                Look(path, declared, value, set);
                changes.RemoveRange(before, changes.Count - before);
            }
            else Look(path, declared, value, set);
        }

        void Look(string path, Type declared, object value, Action<object> set)
        {
            if (value == null)
            {
                Values[path] = "null";
                if (set != null && Made(declared) is { } made) changes.Add(() => set(made));
                return;
            }
            var type = value.GetType();
            if (IsValue(type))
            {
                Values[path] = value.ToString();
                if (set != null) changes.Add(() => set(Other(value)));
                return;
            }
            if (shared.TryGetValue(value, out string name))
            {
                Values[path] = "the program's " + name;
                if (set != null && Made(declared) is { } own) changes.Add(() => set(own));
                return;
            }
            if (value is Delegate d)
            {
                Values[path] = $"{d.Method.DeclaringType}.{d.Method.Name}";
                return;
            }
            if (!type.IsValueType)
            {
                if (Met.TryGetValue(value, out string first))
                {
                    Values[path] = "the one at " + first;
                    return;
                }
                Met[value] = path;
            }
            if (value is Array a) VisitArray(path, type.GetElementType(), a);
            else if (type.IsGenericType && VisitCollection(path, type, value)) { }
            else
            {
                for (var t = type; t != null && t != typeof(object); t = t.BaseType)
                    foreach (var f in t.GetFields(Declared))
                    {
                        // a readonly field never changes, what hangs on it does; a readonly struct is changed as a whole
                        bool settable = !f.IsInitOnly || type.IsValueType;
                        Visit($"{(path == "" ? "" : path + ".")}{Name(f)}", f.FieldType, f.GetValue(value), settable ? v => f.SetValue(value, v) : null);
                    }
                if (type.IsValueType && set != null) changes.Add(() => set(value));      // the boxed copy, changed by now, back in its place
            }
        }

        // An auto property's field is called by the property.
        static string Name(FieldInfo f) => f.Name[0] == '<' ? f.Name.Substring(1, f.Name.IndexOf('>') - 1) : f.Name;

        void VisitArray(string path, Type element, Array a)
        {
            if (a.Rank != 1 || IsValue(element) && a.Length > Buffer)
            {
                Values[path] = $"{a.Length}: {string.Join(",", a.Cast<object>())}";
                if (a.Rank == 1) changes.Add(() => { for (int i = 0; i < a.Length; i++) a.SetValue(Other(a.GetValue(i)), i); });
                return;
            }
            Values[path + ".Length"] = a.Length.ToString();
            for (int i = 0; i < a.Length; i++)
            {
                int at = i;
                Visit($"{path}[{i}]", element, a.GetValue(i), v => a.SetValue(v, at));
            }
        }

        bool VisitCollection(string path, Type type, object value)
        {
            var kind = type.GetGenericTypeDefinition();
            var element = type.GetGenericArguments()[^1];
            if (kind == typeof(Dictionary<,>))
            {
                var map = (IDictionary)value;
                var key = type.GetGenericArguments()[0];
                Values[path + ".Count"] = map.Count.ToString();
                foreach (var k in map.Keys.Cast<object>().OrderBy(k => k.ToString(), StringComparer.Ordinal).ToList())
                    Visit($"{path}[{k}]", element, map[k], v => map[k] = v);
                if (IsValue(key)) changes.Add(() => map[key == typeof(string) ? "another" : Convert.ChangeType(99, key)] = Made(element) ?? Default(element));
                return true;
            }
            if (kind != typeof(List<>) && kind != typeof(HashSet<>) && kind != typeof(Queue<>) && kind != typeof(Stack<>)) return false;
            var items = ((IEnumerable)value).Cast<object>().ToList();
            if (kind == typeof(HashSet<>)) items = items.OrderBy(i => i.ToString(), StringComparer.Ordinal).ToList();
            Values[path + ".Count"] = items.Count.ToString();
            for (int i = 0; i < items.Count; i++)
            {
                int at = i;
                Visit($"{path}[{i}]", element, items[i], value is IList list ? v => list[at] = v : null);
            }
            string add = kind == typeof(Queue<>) ? "Enqueue" : kind == typeof(Stack<>) ? "Push" : "Add";
            changes.Add(() => type.GetMethod(add).Invoke(value, new[] { IsValue(element) ? Other(Default(element)) : Made(element) ?? Default(element) }));
            return true;
        }

        static object Default(Type t) => t == typeof(string) ? "" : t.IsValueType ? Activator.CreateInstance(t) : null;

        // Something for an empty reference; null when the type can't be made just so.
        static object Made(Type t)
        {
            if (t == typeof(string)) return "something";
            if (t.IsArray && t.GetArrayRank() == 1) return Array.CreateInstance(t.GetElementType(), 1);
            if (t.IsValueType) return Nullable.GetUnderlyingType(t) is { } of ? Default(of) : Default(t);
            return typeof(Delegate).IsAssignableFrom(t) || t.IsAbstract || t.IsInterface || t.GetConstructor(Type.EmptyTypes) == null ? null : Activator.CreateInstance(t);
        }

        static object Other(object v) => v switch
        {
            bool b => !b,
            string s => s + "+",
            char c => (char)(c + 1),
            float f => f + 1,
            double d => d + 1,
            Enum e => Enum.ToObject(e.GetType(), unchecked(Convert.ToInt64(e) + 1)),
            byte n => unchecked((byte)(n + 1)),
            sbyte n => unchecked((sbyte)(n + 1)),
            short n => unchecked((short)(n + 1)),
            ushort n => unchecked((ushort)(n + 1)),
            int n => unchecked(n + 1),
            uint n => unchecked(n + 1),
            long n => unchecked(n + 1),
            ulong n => unchecked(n + 1),
            null => null,
            _ => throw new NotSupportedException(v.GetType().ToString()),
        };
    }
}
