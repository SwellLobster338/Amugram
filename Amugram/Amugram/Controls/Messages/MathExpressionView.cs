using System;
using System.Collections.Generic;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls.Messages
{
    /// <summary>
    /// Small, bounded XAML renderer for the math subset used in rich messages.
    /// It intentionally avoids WebView, native math libraries and bitmap caches.
    /// </summary>
    public sealed class MathExpressionView : StackPanel
    {
        private const int MaxExpressionLength = 2048;
        private const int MaxNodeCount = 512;
        private const int MaxDepth = 16;

        private abstract class Node { }
        private sealed class SequenceNode : Node { public readonly List<Node> Items = new List<Node>(); }
        private sealed class GlyphNode : Node
        {
            public string Value;
            public bool Italic;
            public bool IsOperator;
        }
        private sealed class FractionNode : Node { public Node Numerator; public Node Denominator; }
        private sealed class RadicalNode : Node { public Node Radicand; }
        private sealed class ScriptNode : Node { public Node Base; public Node Subscript; public Node Superscript; }
        private sealed class SpaceNode : Node { public double Width; }

        private static readonly Dictionary<string, string> Symbols = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "alpha", "α" }, { "beta", "β" }, { "gamma", "γ" }, { "delta", "δ" },
            { "epsilon", "ε" }, { "theta", "θ" }, { "lambda", "λ" }, { "mu", "μ" },
            { "pi", "π" }, { "rho", "ρ" }, { "sigma", "σ" }, { "phi", "φ" },
            { "omega", "ω" }, { "Gamma", "Γ" }, { "Delta", "Δ" }, { "Theta", "Θ" },
            { "Lambda", "Λ" }, { "Pi", "Π" }, { "Sigma", "Σ" }, { "Phi", "Φ" },
            { "Omega", "Ω" }, { "infty", "∞" }, { "times", "×" }, { "cdot", "·" },
            { "pm", "±" }, { "le", "≤" }, { "leq", "≤" }, { "ge", "≥" },
            { "geq", "≥" }, { "neq", "≠" }, { "approx", "≈" }, { "to", "→" },
            { "rightarrow", "→" }, { "leftarrow", "←" }, { "partial", "∂" },
            { "nabla", "∇" }, { "sum", "∑" }, { "int", "∫" }, { "oint", "∮" }
        };

        private MathExpressionView(Node root, Brush foreground, double fontSize)
        {
            Orientation = Orientation.Horizontal;
            VerticalAlignment = VerticalAlignment.Center;
            Spacing = 0;
            Foreground = foreground;
            FontSize = Math.Max(8, Math.Min(32, fontSize));
            RenderChildren(this, root, foreground, FontSize, 0);
        }

        public Brush Foreground { get; private set; }
        public double FontSize { get; private set; }

        /// <summary>
        /// Builds a visual only for a complete supported expression. On false,
        /// callers should show the original expression unchanged.
        /// </summary>
        public static bool TryCreate(string source, Brush foreground, double fontSize, out MathExpressionView view)
        {
            view = null;
            if (string.IsNullOrEmpty(source) || source.Length > MaxExpressionLength) return false;
            try
            {
                var parser = new Parser(source);
                if (!parser.TryParse(out var root)) return false;
                view = new MathExpressionView(root, foreground, fontSize);
                return true;
            }
            catch
            {
                view = null;
                return false;
            }
        }

        private static void RenderChildren(Panel panel, Node node, Brush foreground, double fontSize, int depth)
        {
            if (depth > MaxDepth) return;
            if (node is SequenceNode sequence)
            {
                foreach (var child in sequence.Items) RenderNode(panel, child, foreground, fontSize, depth + 1);
                return;
            }
            RenderNode(panel, node, foreground, fontSize, depth + 1);
        }

        private static void RenderNode(Panel panel, Node node, Brush foreground, double fontSize, int depth)
        {
            if (node == null || depth > MaxDepth) return;
            if (node is GlyphNode glyph)
            {
                panel.Children.Add(new TextBlock { Text = glyph.Value, FontSize = fontSize,
                    FontStyle = glyph.Italic ? FontStyle.Italic : FontStyle.Normal,
                    Foreground = foreground, VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.NoWrap });
            }
            else if (node is SpaceNode space)
            {
                panel.Children.Add(new Border { Width = Math.Min(fontSize * 2, space.Width * fontSize), Height = 1 });
            }
            else if (node is FractionNode fraction)
            {
                var stack = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 1, 0) };
                var numerator = CreateNodePanel(fraction.Numerator, foreground, fontSize * .82, depth + 1);
                numerator.HorizontalAlignment = HorizontalAlignment.Center;
                stack.Children.Add(numerator);
                stack.Children.Add(new Border { Height = 1, MinWidth = fontSize * .65, Background = foreground,
                    HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 1, 0, 1) });
                var denominator = CreateNodePanel(fraction.Denominator, foreground, fontSize * .82, depth + 1);
                denominator.HorizontalAlignment = HorizontalAlignment.Center;
                stack.Children.Add(denominator);
                panel.Children.Add(stack);
            }
            else if (node is RadicalNode radical)
            {
                var root = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                root.Children.Add(new TextBlock { Text = "√", FontSize = fontSize * 1.15, Foreground = foreground,
                    VerticalAlignment = VerticalAlignment.Center, FontFamily = new FontFamily("Cambria Math") });
                var radicand = CreateNodePanel(radical.Radicand, foreground, fontSize * .92, depth + 1);
                root.Children.Add(new Border { Child = radicand, BorderBrush = foreground, BorderThickness = new Thickness(0, 1, 0, 0),
                    Padding = new Thickness(2, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
                panel.Children.Add(root);
            }
            else if (node is ScriptNode script)
            {
                panel.Children.Add(RenderScript(script, foreground, fontSize, depth + 1));
            }
        }

        private static FrameworkElement RenderScript(ScriptNode script, Brush foreground, double fontSize, int depth)
        {
            var isLargeOperator = script.Base is GlyphNode op && op.IsOperator;
            var grid = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0) };
            if (isLargeOperator)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                if (script.Superscript != null)
                {
                    var upper = CreateNodePanel(script.Superscript, foreground, fontSize * .56, depth + 1);
                    upper.HorizontalAlignment = HorizontalAlignment.Center;
                    Grid.SetRow(upper, 0); grid.Children.Add(upper);
                }
                var basis = CreateNodePanel(script.Base, foreground, fontSize * 1.35, depth + 1);
                basis.HorizontalAlignment = HorizontalAlignment.Center;
                Grid.SetRow(basis, 1); grid.Children.Add(basis);
                if (script.Subscript != null)
                {
                    var lower = CreateNodePanel(script.Subscript, foreground, fontSize * .56, depth + 1);
                    lower.HorizontalAlignment = HorizontalAlignment.Center;
                    Grid.SetRow(lower, 2); grid.Children.Add(lower);
                }
                return grid;
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var basePanel = CreateNodePanel(script.Base, foreground, fontSize, depth + 1);
            Grid.SetRow(basePanel, 1); Grid.SetColumn(basePanel, 0); grid.Children.Add(basePanel);
            if (script.Superscript != null)
            {
                var upper = CreateNodePanel(script.Superscript, foreground, fontSize * .62, depth + 1);
                Grid.SetRow(upper, 0); Grid.SetColumn(upper, 1); grid.Children.Add(upper);
            }
            if (script.Subscript != null)
            {
                var lower = CreateNodePanel(script.Subscript, foreground, fontSize * .62, depth + 1);
                Grid.SetRow(lower, 1); Grid.SetColumn(lower, 1); grid.Children.Add(lower);
            }
            return grid;
        }

        private static StackPanel CreateNodePanel(Node node, Brush foreground, double fontSize, int depth)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            RenderChildren(panel, node, foreground, fontSize, depth + 1);
            return panel;
        }

        private sealed class Parser
        {
            private readonly string _source;
            private int _index;
            private int _nodes;

            public Parser(string source) { _source = source; }

            public bool TryParse(out Node root)
            {
                root = ParseSequence(false, 0);
                return root is SequenceNode && _index == _source.Length && _nodes <= MaxNodeCount;
            }

            private SequenceNode ParseSequence(bool grouped, int depth)
            {
                if (depth > MaxDepth) throw new FormatException();
                var sequence = new SequenceNode(); CountNode();
                while (_index < _source.Length)
                {
                    if (_source[_index] == '}')
                    {
                        if (!grouped) throw new FormatException();
                        _index++; return sequence;
                    }
                    if (char.IsWhiteSpace(_source[_index]))
                    {
                        while (_index < _source.Length && char.IsWhiteSpace(_source[_index])) _index++;
                        sequence.Items.Add(new SpaceNode { Width = .45 }); CountNode(); continue;
                    }
                    if (_source[_index] == '$') { _index++; continue; }
                    var basis = ParseBase(depth + 1);
                    if (basis == null) throw new FormatException();
                    Node subscript = null, superscript = null;
                    while (_index < _source.Length && (_source[_index] == '_' || _source[_index] == '^'))
                    {
                        var type = _source[_index++];
                        var value = ParseScriptAtom(depth + 1);
                        if (type == '_') { if (subscript != null) throw new FormatException(); subscript = value; }
                        else { if (superscript != null) throw new FormatException(); superscript = value; }
                    }
                    sequence.Items.Add(subscript != null || superscript != null
                        ? (Node)new ScriptNode { Base = basis, Subscript = subscript, Superscript = superscript }
                        : basis);
                    CountNode();
                }
                if (grouped) throw new FormatException();
                return sequence;
            }

            private Node ParseBase(int depth)
            {
                if (depth > MaxDepth || _index >= _source.Length) throw new FormatException();
                var c = _source[_index];
                if (c == '{') { _index++; return ParseSequence(true, depth + 1); }
                if (c == '\\') return ParseCommand(depth + 1);
                if (c == '^' || c == '_') throw new FormatException();
                _index++;
                return new GlyphNode { Value = c.ToString(), Italic = char.IsLetter(c) && c < 128 };
            }

            private Node ParseCommand(int depth)
            {
                _index++;
                if (_index >= _source.Length) throw new FormatException();
                var start = _index;
                if (!char.IsLetter(_source[_index]))
                {
                    var escaped = _source[_index++];
                    if (char.IsWhiteSpace(escaped) || escaped == '~') return new SpaceNode { Width = .45 };
                    if (escaped == ',' || escaped == ';' || escaped == ':') return new SpaceNode { Width = .35 };
                    if (escaped == '!') return new SpaceNode { Width = .15 };
                    if (escaped == '{' || escaped == '}' || escaped == '_' || escaped == '^') return new GlyphNode { Value = escaped.ToString() };
                    throw new FormatException();
                }
                while (_index < _source.Length && char.IsLetter(_source[_index])) _index++;
                var command = _source.Substring(start, _index - start);
                if (command == "frac")
                {
                    var numerator = ParseRequiredGroup(depth + 1);
                    var denominator = ParseRequiredGroup(depth + 1);
                    CountNode(); return new FractionNode { Numerator = numerator, Denominator = denominator };
                }
                if (command == "sqrt") { var radicand = ParseRequiredGroup(depth + 1); CountNode(); return new RadicalNode { Radicand = radicand }; }
                if (command == "left" || command == "right") return ParseBase(depth + 1);
                if (command == "quad" || command == "qquad") return new SpaceNode { Width = command == "quad" ? 1 : 2 };
                if (command == ";" || command == "," || command == ":") return new SpaceNode { Width = .35 };
                if (Symbols.TryGetValue(command, out var symbol))
                {
                    var op = command == "int" || command == "oint" || command == "sum";
                    return new GlyphNode { Value = symbol, Italic = symbol.Length == 1 && char.IsLetter(symbol[0]), IsOperator = op };
                }
                throw new FormatException();
            }

            private Node ParseRequiredGroup(int depth)
            {
                SkipSpaces();
                if (_index >= _source.Length || _source[_index] != '{') throw new FormatException();
                _index++;
                return ParseSequence(true, depth + 1);
            }

            private Node ParseScriptAtom(int depth)
            {
                if (depth > MaxDepth || _index >= _source.Length) throw new FormatException();
                if (_source[_index] == '{') return ParseRequiredGroup(depth + 1);
                return ParseBase(depth + 1);
            }

            private void SkipSpaces()
            {
                while (_index < _source.Length && char.IsWhiteSpace(_source[_index])) _index++;
            }

            private void CountNode()
            {
                if (++_nodes > MaxNodeCount) throw new FormatException();
            }
        }
    }
}
