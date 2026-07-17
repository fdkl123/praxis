using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace Ecs.Feval.Formatting
{
    /// <summary>One link of the result-formatting chain.</summary>
    public interface IFormatter
    {
        /// <summary>Returns a rendering of <paramref name="value"/>, or null to pass to the next link.</summary>
        string Format(object value, FormatterChain chain);
    }

    /// <summary>
    /// Responsibility chain: custom (host-registered) formatters run first, then the
    /// built-ins (primitive → collection → object), ending at ToString().
    /// </summary>
    public sealed class FormatterChain
    {
        private readonly List<IFormatter> _custom = new List<IFormatter>();
        private readonly IFormatter[] _builtin =
        {
            new PrimitiveFormatter(),
            new CollectionFormatter(),
        };

        public int MaxDepth { get; set; } = 3;
        public int MaxCollectionItems { get; set; } = 32;

        public void Register(IFormatter formatter)
        {
            if (formatter != null)
                _custom.Insert(0, formatter); // most recent wins
        }

        public string Format(object value)
        {
            if (value == null)
                return "null";

            foreach (var formatter in _custom)
            {
                var result = formatter.Format(value, this);
                if (result != null) return result;
            }
            foreach (var formatter in _builtin)
            {
                var result = formatter.Format(value, this);
                if (result != null) return result;
            }
            return value.ToString();
        }
    }

    /// <summary>Adapts a Func&lt;object,string&gt; dumper (old RegisterDumper API).</summary>
    public sealed class DelegateFormatter : IFormatter
    {
        private readonly Func<object, string> _dumper;

        public DelegateFormatter(Func<object, string> dumper)
        {
            _dumper = dumper ?? throw new ArgumentNullException(nameof(dumper));
        }

        public string Format(object value, FormatterChain chain) => _dumper(value);
    }

    internal sealed class PrimitiveFormatter : IFormatter
    {
        public string Format(object value, FormatterChain chain)
        {
            switch (value)
            {
                case string s: return s;
                case char c: return c.ToString();
                case bool b: return b ? "True" : "False";
                case float f: return f.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                case double d: return d.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                case IFormattable formattable when value.GetType().IsPrimitive || value is decimal:
                    return formattable.ToString(null, System.Globalization.CultureInfo.InvariantCulture);
                case Type type: return type.FullName ?? type.Name;
                default: return value.GetType().IsEnum ? value.ToString() : null;
            }
        }
    }

    internal sealed class CollectionFormatter : IFormatter
    {
        public string Format(object value, FormatterChain chain)
        {
            if (value is string || !(value is IEnumerable enumerable))
                return null;

            var sb = new StringBuilder();
            sb.Append('[');
            var count = 0;
            foreach (var item in enumerable)
            {
                if (count > 0) sb.Append(", ");
                if (count >= chain.MaxCollectionItems)
                {
                    sb.Append('…');
                    break;
                }
                sb.Append(chain.Format(item));
                count++;
            }
            sb.Append(']');

            if (value is ICollection collection)
                sb.Append(" (Count=").Append(collection.Count).Append(')');
            return sb.ToString();
        }
    }
}
