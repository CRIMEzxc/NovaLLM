using System.Globalization;
using System.Text.Json.Nodes;

namespace Nova.Services.Tools;

/// <summary>Exact date and time. Models don't know by themselves what day it is.</summary>
public class ClockTool : Tool
{
    public override string Name => "get_time";
    public override string Title => "Clock";
    public override string Description => "Get the current local date, time, weekday and time zone of the user's computer. Use it whenever the answer depends on today's date or the time.";

    public override Task<string> RunAsync(JsonObject args, CancellationToken ct)
    {
        var now = DateTimeOffset.Now;
        var tz = TimeZoneInfo.Local;
        return Task.FromResult($"{now:yyyy-MM-dd HH:mm:ss} ({now:dddd}), time zone {tz.Id}, UTC{now:zzz}");
    }

    public override string Describe(JsonObject args) => "";
}

/// <summary>Exact calculation. Language models often miscalculate in their head.</summary>
public class CalculatorTool : Tool
{
    public override string Name => "calculate";
    public override string Title => "Calculator";
    public override string Description => "Evaluate a math expression exactly. Supports + - * / ^ % and parentheses, and sqrt, abs, round, floor, ceil, sin, cos, tan, log (base 10), ln, exp, min, max, pi, e. Always use this instead of doing arithmetic in your head.";
    public override JsonObject Parameters => Schema(("expression", "string", "The expression, for example (12.5 * 4) / sqrt(16)", true));

    public override Task<string> RunAsync(JsonObject args, CancellationToken ct)
    {
        var expr = Str(args, "expression");
        if (expr.Trim().Length == 0) throw new ToolException("The expression is empty.");
        var value = new MathParser(expr).Parse();
        return Task.FromResult($"{expr} = {Format(value)}");
    }

    public override string Describe(JsonObject args) => Str(args, "expression");

    private static string Format(double v) => double.IsFinite(v)
        ? Math.Round(v, 12).ToString("G15", CultureInfo.InvariantCulture)
        : throw new ToolException("The result is not a finite number (for example, division by zero).");
}

/// <summary>Simple, safe expression evaluator: it only calculates, it can't run anything else.</summary>
public class MathParser(string text)
{
    private int _i;

    public double Parse()
    {
        if (text.Length > 500) throw new ToolException("The expression is too long.");
        var v = Sum();
        Skip();
        if (_i < text.Length) throw new ToolException($"I don't understand \"{text[_i..]}\".");
        return v;
    }

    private void Skip() { while (_i < text.Length && char.IsWhiteSpace(text[_i])) _i++; }
    private bool Eat(char c) { Skip(); if (_i < text.Length && text[_i] == c) { _i++; return true; } return false; }

    private double Sum()
    {
        var v = Product();
        while (true)
        {
            if (Eat('+')) v += Product();
            else if (Eat('-')) v -= Product();
            else return v;
        }
    }

    private double Product()
    {
        var v = Power();
        while (true)
        {
            if (Eat('*') || Eat('×')) v *= Power();
            else if (Eat('/') || Eat('÷')) v /= Power();
            else if (Eat('%')) v %= Power();
            else return v;
        }
    }

    private double Power()
    {
        var v = Unary();
        return Eat('^') ? Math.Pow(v, Power()) : v; // right-associative: 2^3^2 = 2^9
    }

    private double Unary() => Eat('-') ? -Unary() : Eat('+') ? Unary() : Atom();

    private double Atom()
    {
        Skip();
        if (Eat('(')) { var v = Sum(); if (!Eat(')')) throw new ToolException("A closing parenthesis is missing."); return v; }
        int start = _i;
        if (_i < text.Length && (char.IsDigit(text[_i]) || text[_i] == '.'))
        {
            while (_i < text.Length && (char.IsDigit(text[_i]) || text[_i] is '.' or '_')) _i++;
            if (_i < text.Length && text[_i] is 'e' or 'E' && _i + 1 < text.Length && (char.IsDigit(text[_i + 1]) || text[_i + 1] is '-' or '+'))
            {
                _i += 2;
                while (_i < text.Length && char.IsDigit(text[_i])) _i++;
            }
            var s = text[start.._i].Replace("_", "");
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : throw new ToolException($"\"{s}\" is not a number.");
        }
        while (_i < text.Length && char.IsLetter(text[_i])) _i++;
        var name = text[start.._i].ToLowerInvariant();
        if (name.Length == 0) throw new ToolException(_i < text.Length ? $"Unexpected \"{text[_i]}\"." : "The expression ends too early.");
        switch (name)
        {
            case "pi": return Math.PI;
            case "e": return Math.E;
        }
        if (!Eat('(')) throw new ToolException($"Unknown name \"{name}\".");
        var a = new List<double> { Sum() };
        while (Eat(',')) a.Add(Sum());
        if (!Eat(')')) throw new ToolException("A closing parenthesis is missing.");
        double One() => a.Count == 1 ? a[0] : throw new ToolException($"{name}() takes one number.");
        return name switch
        {
            "sqrt" => Math.Sqrt(One()), "abs" => Math.Abs(One()), "floor" => Math.Floor(One()), "ceil" => Math.Ceiling(One()),
            "round" => a.Count == 2 ? Math.Round(a[0], (int)a[1], MidpointRounding.AwayFromZero) : Math.Round(One(), MidpointRounding.AwayFromZero),
            "sin" => Math.Sin(One()), "cos" => Math.Cos(One()), "tan" => Math.Tan(One()),
            "log" => Math.Log10(One()), "ln" => Math.Log(One()), "exp" => Math.Exp(One()),
            "min" => a.Min(), "max" => a.Max(),
            _ => throw new ToolException($"Unknown function \"{name}\".")
        };
    }
}
