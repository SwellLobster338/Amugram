using System;
using System.Collections.Generic;
using System.Text;

namespace Amugram.Common
{
    /// <summary>
    /// Converts the small, common subset of LaTeX used in chat math blocks to
    /// readable Unicode text. Unsupported syntax is reported to the caller so
    /// it can preserve the original source verbatim.
    /// </summary>
    public static class LatexReadableFormatter
    {
        private const int MaxInputLength = 4096;
        private const int MaxOutputLength = 8192;
        private const int MaxDepth = 32;

        private static readonly Dictionary<string, string> Symbols = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "alpha", "α" }, { "beta", "β" }, { "gamma", "γ" }, { "delta", "δ" },
            { "epsilon", "ε" }, { "varepsilon", "ϵ" }, { "zeta", "ζ" }, { "eta", "η" },
            { "theta", "θ" }, { "vartheta", "ϑ" }, { "iota", "ι" }, { "kappa", "κ" },
            { "lambda", "λ" }, { "mu", "μ" }, { "nu", "ν" }, { "xi", "ξ" },
            { "pi", "π" }, { "varpi", "ϖ" }, { "rho", "ρ" }, { "sigma", "σ" },
            { "tau", "τ" }, { "upsilon", "υ" }, { "phi", "φ" }, { "varphi", "ϕ" },
            { "chi", "χ" }, { "psi", "ψ" }, { "omega", "ω" },
            { "Gamma", "Γ" }, { "Delta", "Δ" }, { "Theta", "Θ" }, { "Lambda", "Λ" },
            { "Xi", "Ξ" }, { "Pi", "Π" }, { "Sigma", "Σ" }, { "Phi", "Φ" },
            { "Psi", "Ψ" }, { "Omega", "Ω" },
            { "infty", "∞" }, { "int", "∫" }, { "oint", "∮" }, { "sum", "∑" },
            { "prod", "∏" }, { "partial", "∂" }, { "nabla", "∇" }, { "sqrt", "√" },
            { "cdot", "·" }, { "times", "×" }, { "div", "÷" }, { "pm", "±" }, { "mp", "∓" },
            { "le", "≤" }, { "leq", "≤" }, { "ge", "≥" }, { "geq", "≥" },
            { "neq", "≠" }, { "approx", "≈" }, { "equiv", "≡" }, { "propto", "∝" },
            { "rightarrow", "→" }, { "to", "→" }, { "leftarrow", "←" }, { "leftrightarrow", "↔" },
            { "Rightarrow", "⇒" }, { "Leftarrow", "⇐" }, { "mapsto", "↦" },
            { "in", "∈" }, { "notin", "∉" }, { "subset", "⊂" }, { "subseteq", "⊆" },
            { "cup", "∪" }, { "cap", "∩" }, { "forall", "∀" }, { "exists", "∃" },
            { "emptyset", "∅" }, { "degree", "°" }, { "hbar", "ℏ" }, { "ell", "ℓ" },
            { "ldots", "…" }, { "cdots", "⋯" }, { "therefore", "∴" }, { "because", "∵" }
        };

        private static readonly Dictionary<char, char> Superscripts = new Dictionary<char, char>
        {
            { '0', '⁰' }, { '1', '¹' }, { '2', '²' }, { '3', '³' }, { '4', '⁴' },
            { '5', '⁵' }, { '6', '⁶' }, { '7', '⁷' }, { '8', '⁸' }, { '9', '⁹' },
            { '+', '⁺' }, { '-', '⁻' }, { '=', '⁼' }, { '(', '⁽' }, { ')', '⁾' },
            { 'n', 'ⁿ' }, { 'i', 'ⁱ' }, { 'x', 'ˣ' }, { 'y', 'ʸ' }
        };

        private static readonly Dictionary<char, char> Subscripts = new Dictionary<char, char>
        {
            { '0', '₀' }, { '1', '₁' }, { '2', '₂' }, { '3', '₃' }, { '4', '₄' },
            { '5', '₅' }, { '6', '₆' }, { '7', '₇' }, { '8', '₈' }, { '9', '₉' },
            { '+', '₊' }, { '-', '₋' }, { '=', '₌' }, { '(', '₍' }, { ')', '₎' },
            { 'a', 'ₐ' }, { 'e', 'ₑ' }, { 'h', 'ₕ' }, { 'i', 'ᵢ' }, { 'j', 'ⱼ' },
            { 'k', 'ₖ' }, { 'l', 'ₗ' }, { 'm', 'ₘ' }, { 'n', 'ₙ' }, { 'o', 'ₒ' },
            { 'p', 'ₚ' }, { 'r', 'ᵣ' }, { 's', 'ₛ' }, { 't', 'ₜ' }, { 'u', 'ᵤ' },
            { 'v', 'ᵥ' }, { 'x', 'ₓ' }
        };

        public static bool TryFormat(string source, out string formatted)
        {
            formatted = source;
            if (source == null || source.Length == 0 || source.Length > MaxInputLength) return false;
            var index = 0;
            var result = new StringBuilder(Math.Min(source.Length + 16, MaxOutputLength));
            if (!ReadSequence(source, ref index, result, false, 0) || index != source.Length || result.Length > MaxOutputLength)
                return false;
            formatted = result.ToString();
            return true;
        }

        private static bool ReadSequence(string source, ref int index, StringBuilder output, bool inGroup, int depth)
        {
            if (depth > MaxDepth) return false;
            while (index < source.Length)
            {
                var c = source[index];
                if (c == '}') return inGroup;
                if (c == '{')
                {
                    index++;
                    if (!ReadSequence(source, ref index, output, true, depth + 1) || index >= source.Length || source[index] != '}') return false;
                    index++;
                }
                else if (c == '^' || c == '_')
                {
                    index++;
                    if (!ReadAtom(source, ref index, out var atom, depth + 1)) return false;
                    var map = c == '^' ? Superscripts : Subscripts;
                    var converted = new StringBuilder(atom.Length);
                    foreach (var item in atom)
                    {
                        if (!map.TryGetValue(item, out var mapped))
                        {
                            converted.Clear();
                            break;
                        }
                        converted.Append(mapped);
                    }
                    if (converted.Length == atom.Length) output.Append(converted);
                    else
                    {
                        // Keep the readable-source fallback, but use Unicode
                        // script brackets instead of leaking LaTeX control
                        // markers into otherwise successfully formatted math.
                        output.Append(c == '^' ? '⁽' : '₍');
                        output.Append(atom.Replace('-', '−'));
                        output.Append(c == '^' ? '⁾' : '₎');
                    }
                }
                else if (c == '\\')
                {
                    index++;
                    if (!ReadCommand(source, ref index, output, depth + 1)) return false;
                }
                else if (c == '$') index++;
                else { output.Append(c); index++; }

                if (output.Length > MaxOutputLength) return false;
            }
            return !inGroup;
        }

        private static bool ReadAtom(string source, ref int index, out string atom, int depth)
        {
            atom = null;
            if (index >= source.Length || depth > MaxDepth) return false;
            var result = new StringBuilder();
            if (source[index] == '{')
            {
                index++;
                if (!ReadSequence(source, ref index, result, true, depth + 1) || index >= source.Length || source[index] != '}') return false;
                index++;
            }
            else if (source[index] == '\\')
            {
                index++;
                if (!ReadCommand(source, ref index, result, depth + 1)) return false;
            }
            else result.Append(source[index++]);
            atom = result.ToString();
            return true;
        }

        private static bool ReadCommand(string source, ref int index, StringBuilder output, int depth)
        {
            if (index >= source.Length) return false;
            if (source[index] == '\\') { output.AppendLine(); index++; return true; }
            var start = index;
            if (char.IsLetter(source[index]))
            {
                while (index < source.Length && char.IsLetter(source[index])) index++;
                var command = source.Substring(start, index - start);
                if (command == "frac")
                {
                    if (!ReadGroup(source, ref index, out var numerator, depth + 1) ||
                        !ReadGroup(source, ref index, out var denominator, depth + 1)) return false;
                    output.Append(NeedsFractionGrouping(numerator) ? "(" + numerator + ")" : numerator);
                    output.Append('⁄');
                    output.Append(NeedsFractionGrouping(denominator) ? "(" + denominator + ")" : denominator);
                    return true;
                }
                if (command == "sqrt")
                {
                    if (!ReadGroup(source, ref index, out var radicand, depth + 1)) return false;
                    output.Append("√(").Append(radicand).Append(')');
                    return true;
                }
                if (command == "text" || command == "mathrm" || command == "mathbf" || command == "mathit")
                    return ReadGroup(source, ref index, out var text, depth + 1) && AppendBounded(output, text);
                if (command == "left" || command == "right") return true;
                if (command == "quad" || command == "qquad" || command == "," || command == ";" || command == ":" || command == "!")
                {
                    if (command == "quad" || command == "qquad" || command == "," || command == ";" || command == ":") output.Append(' ');
                    return true;
                }
                if (command == "%" || command == "_" || command == "&" || command == "#" || command == "{")
                {
                    output.Append(command);
                    return true;
                }
                if (Symbols.TryGetValue(command, out var symbol))
                {
                    output.Append(symbol);
                    return true;
                }
                return false;
            }
            var escaped = source[index++];
            if (escaped == ',' || escaped == ';' || escaped == ':') output.Append(' ');
            else if (escaped == '!' || escaped == '%' || escaped == '_' || escaped == '&' || escaped == '#' || escaped == '{' || escaped == '}') output.Append(escaped);
            else return false;
            return true;
        }

        private static bool ReadGroup(string source, ref int index, out string value, int depth)
        {
            value = null;
            while (index < source.Length && char.IsWhiteSpace(source[index])) index++;
            if (index >= source.Length || source[index] != '{') return false;
            index++;
            var builder = new StringBuilder();
            if (!ReadSequence(source, ref index, builder, true, depth + 1) || index >= source.Length || source[index] != '}') return false;
            index++;
            value = builder.ToString();
            return true;
        }

        private static bool AppendBounded(StringBuilder output, string value)
        {
            if (value == null || output.Length + value.Length > MaxOutputLength) return false;
            output.Append(value);
            return true;
        }

        private static bool NeedsFractionGrouping(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            return value.IndexOfAny(new[] { '+', '-', '=', '⁄', ' ' }) >= 0;
        }
    }
}
