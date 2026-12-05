using System.Text.RegularExpressions;

namespace Thrust.Graphics;

/// <summary>
/// Adapts shared shader text before it is sent to an OpenGL ES compiler.
/// </summary>
public static partial class ShaderSourceCompatibility
{
    public static int OpenGlEsVersion { get; set; } = 300;

    private static readonly Regex DesktopVersion330 = new(
        @"(?m)^[ \t]*#version[ \t]+330(?:[ \t]+core)?[ \t]*\r?$",
        RegexOptions.CultureInvariant);
    private static readonly Regex DesktopVersion410 = new(
        @"(?m)^[ \t]*#version[ \t]+410(?:[ \t]+core)?[ \t]*\r?$",
        RegexOptions.CultureInvariant);

    public static string Prepare(string source, bool fragmentStage, bool? useOpenGlEs = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        bool gles = useOpenGlEs ?? OperatingSystem.IsAndroid();
        if (!gles)
            return source;

        if (DesktopVersion410.IsMatch(source) && OpenGlEsVersion < 310)
            throw new NotSupportedException("GLSL 4.10 shaders require OpenGL ES 3.1.");

        string transformed = DesktopVersion330.Replace(source, "#version 300 es");
        transformed = DesktopVersion410.Replace(transformed, "#version 310 es");
        transformed = BindingQualifier().Replace(transformed, string.Empty);
        transformed = BindingOnlyLayout().Replace(transformed, string.Empty);
        transformed = LowerFloatPrecision().Replace(transformed, "precision highp float");
        transformed = LowerIntPrecision().Replace(transformed, "precision highp int");

        List<string> precision = [];
        if (!HasPrecision(transformed, "float"))
            precision.Add("precision highp float;");
        if (!HasPrecision(transformed, "int"))
            precision.Add("precision highp int;");
        if (!HasPrecision(transformed, "sampler2D"))
            precision.Add("precision highp sampler2D;");
        if (precision.Count == 0)
            return transformed;

        string newline = transformed.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string[] lines = transformed.Split('\n');
        int insertion = 0;
        bool foundVersion = false;
        for (int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.StartsWith("#version", StringComparison.Ordinal))
            {
                foundVersion = true;
                insertion = i + 1;
                continue;
            }
            if (trimmed.StartsWith("#extension", StringComparison.Ordinal) ||
                trimmed.StartsWith("#define", StringComparison.Ordinal) ||
                trimmed.Length == 0 ||
                trimmed.StartsWith("//", StringComparison.Ordinal))
            {
                if (foundVersion)
                    insertion = i + 1;
                continue;
            }
            break;
        }

        string insertionText = string.Join(newline, precision) + newline;
        if (insertion == 0)
            return insertionText + transformed;
        return string.Join('\n', lines[..insertion]) + newline +
            insertionText +
            string.Join('\n', lines[insertion..]);
    }

    private static bool HasPrecision(string source, string type) =>
        Regex.IsMatch(source, $@"\bprecision\s+\w+\s+{Regex.Escape(type)}\s*;",
            RegexOptions.CultureInvariant);

    [GeneratedRegex(@"precision[ \t]+(?:lowp|mediump)[ \t]+float", RegexOptions.CultureInvariant)]
    private static partial Regex LowerFloatPrecision();

    [GeneratedRegex(@"precision[ \t]+(?:lowp|mediump)[ \t]+int", RegexOptions.CultureInvariant)]
    private static partial Regex LowerIntPrecision();

    [GeneratedRegex(@"\s*,\s*binding[ \t]*=[ \t]*\d+", RegexOptions.CultureInvariant)]
    private static partial Regex BindingQualifier();

    [GeneratedRegex(@"layout[ \t]*\([ \t]*binding[ \t]*=[ \t]*\d+[ \t]*\)[ \t]*", RegexOptions.CultureInvariant)]
    private static partial Regex BindingOnlyLayout();
}
