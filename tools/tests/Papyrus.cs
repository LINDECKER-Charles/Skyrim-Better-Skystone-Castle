using System.Globalization;
using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>Runs the functions of our real Papyrus scripts, with the game played by a <see cref="IHost"/>: what a script decides is tested on its own
/// text, not on a copy. It knows the part of the language that our scripts use; anything else throws, as does a call on None.</summary>
sealed class Papyrus
{
    /// <summary>The native functions, those of the game's own scripts included.</summary>
    public interface IHost
    {
        /// <param name="target">An object of the host, an <see cref="Instance"/> for a native function of its parent, or a <see cref="Library"/>.</param>
        object Call(object target, string function, object[] arguments);

        /// <summary>What an object is once cast to a script or a type of the game; None when it is not one. By default it stays what it is.</summary>
        object Cast(object value, string type) => value;

        /// <summary>Told of each instruction that the script runs, near enough to what the compiler makes of its text. See <see cref="ScriptTime"/>.</summary>
        void Spend(int instructions) { }
    }

    /// <summary>A script named by its global functions, as in <c>Utility.Wait</c>.</summary>
    public sealed record Library(string Name);

    sealed record Function(string[] Parameters, Func<Frame, object>[] Defaults, string[] Body, Function Hidden, int Level);

    sealed record Returned(object Value);

    static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;

    /// <summary>One object that carries the script.</summary>
    public sealed class Instance
    {
        readonly Dictionary<string, object> fields = new(Same);
        readonly Dictionary<string, Function> functions = new(Same);
        readonly Dictionary<Function, Func<Frame, Returned>> compiled = new(ReferenceEqualityComparer.Instance);
        readonly bool states;

        public Instance(string source, IHost host) : this([source], host) { }

        /// <param name="sources">The script last, after the ones it extends: what it writes again takes their place, and <c>Parent</c> reaches it.</param>
        /// <param name="states">Keeps the functions of each state apart, as the game does. Without it, the last one written stands for all, and the host answers <c>GoToState</c>.</param>
        public Instance(string[] sources, IHost host, bool states = false)
        {
            Host = host;
            this.states = states;
            for (int level = 0; level < sources.Length; level++) Read(sources[level], level);
        }

        void Read(string source, int level)
        {
            var lines = Regex.Replace(source, @"\{[^}]*\}", "").Split('\n').Select(l => Regex.Replace(l, @";.*$", "").Trim()).Where(l => l.Length > 0).ToList();
            string state = "";
            for (int i = 0; i < lines.Count; i++)
            {
                if (states && Regex.Match(lines[i], @"^(Auto\s+)?State\s+(\w+)$", RegexOptions.IgnoreCase) is { Success: true } block)
                {
                    state = block.Groups[2].Value + ".";
                    if (block.Groups[1].Success) State = block.Groups[2].Value;
                }
                else if (states && Same.Equals(lines[i], "EndState")) state = "";
                else if (Regex.Match(lines[i], @"^(?:\w+(?:\[\])?\s+)?(?:Function|Event)\s+(\w+)\s*\((.*)\)(.*)$", RegexOptions.IgnoreCase) is { Success: true } opening)
                {
                    if (Regex.IsMatch(opening.Groups[3].Value, @"\bnative\b", RegexOptions.IgnoreCase)) continue;
                    int end = lines.FindIndex(i, l => Regex.IsMatch(l, "^End(Function|Event)$", RegexOptions.IgnoreCase));
                    var parameters = opening.Groups[2].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => Regex.Match(p.Trim(), @"^\S+\s+(\w+)\s*(?:=\s*(.+))?$")).ToList();
                    string name = state + opening.Groups[1].Value;
                    functions[name] = new(parameters.Select(p => p.Groups[1].Value).ToArray(),
                        parameters.Select(p => p.Groups[2].Success ? new Expression(p.Groups[2].Value).Whole() : null).ToArray(), lines.GetRange(i + 1, end - i - 1).ToArray(),
                        functions.TryGetValue(name, out var before) ? before.Level < level ? before : before.Hidden : null, level);
                    i = end;
                }
                else if (Regex.Match(lines[i], @"^(\w+(?:\[\])?)\s+(?:Property\s+)?(\w+)(?:\s*=\s*(.+?))?(?:\s+(?:Auto|AutoReadOnly|Hidden))*$", RegexOptions.IgnoreCase) is { Success: true } field && !Same.Equals(field.Groups[1].Value, "ScriptName"))
                    fields[field.Groups[2].Value] = field.Groups[3].Success ? new Expression(field.Groups[3].Value).Whole()(new Frame(this)) : Empty(field.Groups[1].Value);
            }
        }

        internal IHost Host { get; }

        /// <summary>The state it is in, once told apart.</summary>
        public string State { get; private set; } = "";

        public object this[string field]
        {
            get => fields.TryGetValue(field, out var value) ? value : throw new KeyNotFoundException($"no property or variable {field}");
            set => fields[field] = fields.ContainsKey(field) ? value : throw new KeyNotFoundException($"no property or variable {field}");
        }

        internal bool Has(string field) => fields.ContainsKey(field);

        public object Call(string name, params object[] arguments)
        {
            if (states && Same.Equals(name, "GetState")) return State;
            if (states && Same.Equals(name, "GoToState"))
            {
                State = (string)arguments[0];
                return null;
            }
            if (!functions.TryGetValue($"{State}.{name}", out var function) && !functions.TryGetValue(name, out function)) return Host.Call(this, name, arguments);
            return Run(name, function, arguments);
        }

        /// <summary>The version of a function that the script of <paramref name="level"/> has written again.</summary>
        internal object CallParent(string name, int level, object[] arguments)
        {
            functions.TryGetValue(name, out var function);
            while (function != null && function.Level >= level) function = function.Hidden;
            return function == null ? Host.Call(this, name, arguments) : Run(name, function, arguments);
        }

        object Run(string name, Function function, object[] arguments)
        {
            if (!compiled.TryGetValue(function, out var body)) compiled[function] = body = Block(function.Body);
            var frame = new Frame(this, function.Level);
            for (int i = 0; i < function.Parameters.Length; i++)
                frame.Locals[function.Parameters[i]] = i < arguments.Length ? arguments[i] : (function.Defaults[i] ?? throw new InvalidOperationException($"{name} lacks {function.Parameters[i]}"))(frame);
            return body(frame)?.Value;
        }
    }

    sealed class Frame(Instance self, int level = 0)
    {
        public Instance Self { get; } = self;
        public int Level { get; } = level;
        public Dictionary<string, object> Locals { get; } = new(Same);
    }

    static object Empty(string type) => type.ToLowerInvariant() switch { "int" => 0, "float" => 0.0, "bool" => false, "string" => "", _ => null };

    static bool True(object value) => value switch { null => false, bool b => b, int i => i != 0, double d => d != 0, string s => s != "", object[] a => a.Length > 0, _ => true };

    // ---- Statements: each gives what it returns, or null to go on

    static Func<Frame, Returned> Block(string[] lines)
    {
        int at = 0;
        var block = Block(lines, ref at);
        return at == lines.Length ? block : throw new NotSupportedException(lines[at]);
    }

    static Func<Frame, Returned> Block(string[] lines, ref int at)
    {
        var steps = new List<Func<Frame, Returned>>();
        for (; at < lines.Length && !Regex.IsMatch(lines[at], @"^(ElseIf\b|Else$|EndIf$|EndWhile$)", RegexOptions.IgnoreCase); at++) steps.Add(Statement(lines, ref at));
        return frame =>
        {
            foreach (var step in steps)
                if (step(frame) is { } returned) return returned;
            return null;
        };
    }

    static Func<Frame, Returned> Statement(string[] lines, ref int at)
    {
        string line = lines[at];
        if (Regex.Match(line, @"^While\b(.+)$", RegexOptions.IgnoreCase) is { Success: true } loop)
        {
            var goes = new Expression(loop.Groups[1].Value).Whole();
            at++;
            var body = Block(lines, ref at);
            return frame =>
            {
                while (Test(frame, goes))
                {
                    if (body(frame) is { } returned) return returned;
                    Spend(frame);
                }
                return null;
            };
        }
        if (Regex.IsMatch(line, @"^If\b", RegexOptions.IgnoreCase))
        {
            var branches = new List<(Func<Frame, object> When, Func<Frame, Returned> Then)>();
            while (!Same.Equals(lines[at], "EndIf"))
            {
                var head = Regex.Match(lines[at], @"^(?:(?:Else)?If\b(.+)|Else)$", RegexOptions.IgnoreCase);
                at++;
                branches.Add((head.Groups[1].Success ? new Expression(head.Groups[1].Value).Whole() : _ => true, Block(lines, ref at)));
            }
            return frame => branches.FirstOrDefault(b => Test(frame, b.When)).Then?.Invoke(frame);
        }
        if (Regex.Match(line, @"^Return\b(.*)$", RegexOptions.IgnoreCase) is { Success: true } back)
        {
            if (back.Groups[1].Value.Trim().Length == 0) return _ => new(null);
            var result = new Expression(back.Groups[1].Value).Whole();
            return frame =>
            {
                Spend(frame);
                return new(result(frame));
            };
        }
        if (Regex.Match(line, @"^(\w+(?:\[\])?)\s+(\w+)(?:\s*=\s*(.+))?$") is { Success: true } declared)
        {
            var first = declared.Groups[3].Success ? new Expression(declared.Groups[3].Value).Whole() : _ => Empty(declared.Groups[1].Value);
            return frame =>
            {
                Spend(frame);
                frame.Locals[declared.Groups[2].Value] = first(frame);
                return null;
            };
        }
        if (Regex.Match(line, @"^(?:(\w+)|(.+)\[([^\[\]]+)\])\s*(?<by>[-+*/]?)=(?!=)\s*(.+)$") is { Success: true } assigned)
        {
            var value = new Expression(assigned.Groups[4].Value).Whole();
            string by = assigned.Groups["by"].Value, name = assigned.Groups[1].Value;
            if (assigned.Groups[1].Success)
                return frame =>
                {
                    Spend(frame);
                    object next = value(frame);
                    if (by != "") next = Compute(by, frame.Locals.TryGetValue(name, out var before) ? before : frame.Self[name], next);
                    if (frame.Locals.ContainsKey(name)) frame.Locals[name] = next;
                    else frame.Self[name] = next;
                    return null;
                };
            var (array, index) = (new Expression(assigned.Groups[2].Value).Whole(), new Expression(assigned.Groups[3].Value).Whole());
            return frame =>
            {
                Spend(frame);
                var (into, place) = ((object[])array(frame), (int)index(frame));
                into[place] = by == "" ? value(frame) : Compute(by, into[place], value(frame));
                return null;
            };
        }
        if (Regex.Match(line, @"^(.+)\.(\w+)\s*=(?!=)\s*(.+)$") is { Success: true } given)
        {
            var (owner, value) = (new Expression(given.Groups[1].Value).Whole(), new Expression(given.Groups[3].Value).Whole());
            return frame =>
            {
                if (owner(frame) is not Instance other) throw new InvalidOperationException($"{line} on something without a script");
                Spend(frame);
                other[given.Groups[2].Value] = value(frame);
                return null;
            };
        }
        var call = new Expression(line).Whole();
        return frame =>
        {
            call(frame);
            return null;
        };
    }

    static void Spend(Frame frame, int instructions = 1) => frame.Self.Host.Spend(instructions);

    /// The condition, then the jump.
    static bool Test(Frame frame, Func<Frame, object> condition)
    {
        Spend(frame);
        return True(condition(frame));
    }

    static object Compute(string by, object left, object right)
    {
        if (left is string || right is string) return by == "+" ? $"{left}{right}" : throw new NotSupportedException(by);
        if (left is int a && right is int b) return by switch { "+" => a + b, "-" => a - b, "*" => a * b, "/" => a / b, "%" => a % b, _ => throw new NotSupportedException(by) };
        var (x, y) = (Convert.ToDouble(left), Convert.ToDouble(right));
        return by switch { "+" => x + y, "-" => x - y, "*" => x * y, "/" => x / y, _ => throw new NotSupportedException(by) };
    }

    // ---- Expressions, the weakest operator first

    sealed class Expression
    {
        readonly string[] tokens;
        int at;

        public Expression(string text)
        {
            tokens = Regex.Matches(text, @"""[^""]*""|0x[0-9A-Fa-f]+|\d+(?:\.\d+)?|\w+|&&|\|\||[=!<>]=|\S").Select(m => m.Value).ToArray();
        }

        public Func<Frame, object> Whole()
        {
            var all = Either();
            return at == tokens.Length ? all : throw new NotSupportedException(string.Join(" ", tokens));
        }

        bool Take(string token)
        {
            if (at >= tokens.Length || !Same.Equals(tokens[at], token)) return false;
            at++;
            return true;
        }

        void Expect(string token)
        {
            if (!Take(token)) throw new NotSupportedException($"{token} is missing in {string.Join(" ", tokens)}");
        }

        Func<Frame, object> Either()
        {
            var left = Both();
            while (Take("||")) { var (a, b) = (left, Both()); left = f => Joined(f) && (True(a(f)) || True(b(f))); }
            return left;
        }

        Func<Frame, object> Both()
        {
            var left = Comparison();
            while (Take("&&")) { var (a, b) = (left, Comparison()); left = f => Joined(f) && True(a(f)) && True(b(f)); }
            return left;
        }

        /// The first side is copied, then the second one is jumped over.
        static bool Joined(Frame frame)
        {
            Spend(frame, 2);
            return true;
        }

        Func<Frame, object> Comparison()
        {
            var left = Sum();
            while (at < tokens.Length && tokens[at] is "==" or "!=" or "<" or ">" or "<=" or ">=")
            {
                var (a, sign, b) = (left, tokens[at++], Sum());
                left = f =>
                {
                    Spend(f);
                    var (x, y) = (a(f), b(f));
                    if (sign is "==" or "!=") return (x is int or double && y is int or double ? Convert.ToDouble(x) == Convert.ToDouble(y) : Equals(x, y)) == (sign == "==");
                    int order = Convert.ToDouble(x).CompareTo(Convert.ToDouble(y));
                    return sign switch { "<" => order < 0, ">" => order > 0, "<=" => order <= 0, _ => order >= 0 };
                };
            }
            return left;
        }

        Func<Frame, object> Sum() => Chain(Product, "+", "-");

        Func<Frame, object> Product() => Chain(Unary, "*", "/", "%");

        Func<Frame, object> Chain(Func<Func<Frame, object>> next, params string[] signs)
        {
            var left = next();
            while (at < tokens.Length && signs.Contains(tokens[at])) { var (a, sign, b) = (left, tokens[at++], next()); left = f => Counted(f, () => Compute(sign, a(f), b(f))); }
            return left;
        }

        Func<Frame, object> Unary()
        {
            if (Take("!")) { var denied = Unary(); return f => Counted(f, () => !True(denied(f))); }
            if (Take("-")) { var negated = Unary(); return f => Counted(f, () => Compute("-", 0, negated(f))); }
            var value = Postfix();
            while (Take("as")) { var (from, type) = (value, tokens[at++]); value = f => Counted(f, () => As(f, from(f), type)); }
            return value;
        }

        /// An object keeps its identity: the host decides what it is by its class. Only a list and a number change.
        static object As(Frame frame, object value, string type) => type.ToLowerInvariant() switch
        {
            "int" => value is bool yes ? (yes ? 1 : 0) : Convert.ToInt32(Math.Truncate(Convert.ToDouble(value))),
            "float" => Convert.ToDouble(value),
            "bool" => True(value),
            _ => value == null ? null : frame.Self.Host.Cast(value, type),
        };

        Func<Frame, object> Postfix()
        {
            var value = Primary();
            while (at < tokens.Length)
                if (Take("[")) { var (array, index) = (value, Either()); Expect("]"); value = f => Counted(f, () => ((object[])array(f))[(int)index(f)]); }
                else if (Take("."))
                {
                    var (target, name) = (value, tokens[at++]);
                    if (Take("(")) { var given = Arguments(); value = f => Call(f, target(f), name, given.Select(g => g(f)).ToArray()); }
                    else value = f => Counted(f, () => target(f) switch
                    {
                        object[] array when Same.Equals(name, "Length") => array.Length,
                        Instance other => other[name],
                        var other => throw new InvalidOperationException($"{name} of {other ?? "None"}"),
                    });
                }
                else break;
            return value;
        }

        static object Counted(Frame frame, Func<object> instruction)
        {
            Spend(frame);
            return instruction();
        }

        static object Call(Frame frame, object target, string name, object[] arguments) => Counted(frame, () => target switch
        {
            null => throw new InvalidOperationException($"{name}() is called on None"),
            Instance instance => instance.Call(name, arguments),
            object[] array when Same.Equals(name, "Find") => Array.FindIndex(array, a => Equals(a, arguments[0])),
            _ => frame.Self.Host.Call(target, name, arguments),
        });

        List<Func<Frame, object>> Arguments()
        {
            var given = new List<Func<Frame, object>>();
            while (!Take(")"))
            {
                given.Add(Either());
                Take(",");
            }
            return given;
        }

        Func<Frame, object> Primary()
        {
            string token = tokens[at++];
            if (token == "(") { var inner = Either(); Expect(")"); return inner; }
            if (token[0] == '"') return _ => token[1..^1];
            if (token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { int number = Convert.ToInt32(token, 16); return _ => number; }
            if (char.IsDigit(token[0])) { object number = token.Contains('.') ? (object)double.Parse(token, CultureInfo.InvariantCulture) : int.Parse(token); return _ => number; }
            if (!char.IsLetter(token[0]) && token[0] != '_') throw new NotSupportedException(string.Join(" ", tokens));
            switch (token.ToLowerInvariant())
            {
                case "true": return _ => true;
                case "false": return _ => false;
                case "none": return _ => null;
                case "self": return f => f.Self;
                case "parent" when Take("."):
                    string hidden = tokens[at++];
                    Expect("(");
                    var handed = Arguments();
                    return f => f.Self.CallParent(hidden, f.Level, handed.Select(g => g(f)).ToArray());
                case "new":
                    var nothing = Empty(tokens[at++]);
                    Expect("[");
                    var size = Either();
                    Expect("]");
                    return f => Enumerable.Repeat(nothing, (int)size(f)).ToArray();
            }
            if (Take("(")) { var given = Arguments(); return f => Counted(f, () => f.Self.Call(token, given.Select(g => g(f)).ToArray())); }
            return f => f.Locals.TryGetValue(token, out var local) ? local : f.Self.Has(token) ? f.Self[token] : new Library(token);
        }
    }
}
