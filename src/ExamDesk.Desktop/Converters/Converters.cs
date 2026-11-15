using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Desktop.Services;

namespace ExamDesk.Desktop.Converters;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c) => value is not true;
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => value is not true;
}

/// <summary>true → Visible. Parameter "invert" flips it.</summary>
public sealed class BoolVisConverter : IValueConverter
{
    public object Convert(object value, Type t, object? p, CultureInfo c) =>
        (value is true) ^ (p as string == "invert") ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>null / empty string / 0 / empty collection → Collapsed. Parameter "invert" flips it.</summary>
public sealed class HasValueVisConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c)
    {
        var has = value switch
        {
            null => false,
            string s => s.Length > 0,
            int i => i != 0,
            System.Collections.ICollection col => col.Count > 0,
            _ => true
        };
        return has ^ (p as string == "invert") ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Enum → translated label using key "Enum.{Type}.{Value}".</summary>
public sealed class EnumLocConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) =>
        value is null ? "" : L.T($"Enum.{value.GetType().Name}.{value}");
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>First binding = localized format string, the rest are arguments.</summary>
public sealed class LocFormatConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type t, object? p, CultureInfo c)
    {
        if (values.Length == 0 || values[0] is not string format) return "";
        try { return string.Format(Localizer.Instance.Culture, format, values.Skip(1).Select(v => v == DependencyProperty.UnsetValue ? "" : v).ToArray()); }
        catch (FormatException) { return format; }
    }
    public object[] ConvertBack(object value, Type[] t, object? p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Radio buttons bound to an enum: IsChecked="{Binding Mode, Converter={StaticResource EnumEq}, ConverterParameter=Dark}".</summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value?.ToString() == p?.ToString();
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) =>
        value is true && p is string s ? Enum.Parse(t.IsGenericType ? Nullable.GetUnderlyingType(t)! : t, s) : Binding.DoNothing;
}

public sealed class StringEqualsConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => string.Equals(value?.ToString(), p?.ToString(), StringComparison.OrdinalIgnoreCase);
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => value is true ? p! : Binding.DoNothing;
}

/// <summary>UTC DateTime → local, formatted with the UI culture. Parameter: "date", "time" or a format string.</summary>
public sealed class LocalTimeConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c)
    {
        if (value is not DateTime d) return "—";
        var local = d.Kind == DateTimeKind.Local ? d : DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime();
        var culture = Localizer.Instance.Culture;
        return (p as string) switch
        {
            "date" => local.ToString("d", culture),
            "time" => local.ToString("t", culture),
            { Length: > 0 } fmt => local.ToString(fmt, culture),
            _ => local.ToString("g", culture)
        };
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class DurationConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value is TimeSpan ts ? Format(ts) : "—";
    public static string Format(TimeSpan ts) => ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"mm\:ss");
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>bool? passed → success/danger/muted brush. Parameter "soft" returns the background variant.</summary>
public sealed class PassBrushConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c)
    {
        var soft = p as string == "soft";
        var key = value switch
        {
            true => soft ? "Brush.SuccessSoft" : "Brush.Success",
            false => soft ? "Brush.DangerSoft" : "Brush.Danger",
            _ => soft ? "Brush.AccentSoft" : "Brush.AccentText"
        };
        return Application.Current.FindResource(key);
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class PassTextConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value switch
    {
        true => L.T("Result.Passed"),
        false => L.T("Result.Failed"),
        _ => L.T("Result.NoThreshold")
    };
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class PercentConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value switch
    {
        double d => d.ToString("0.#", Localizer.Instance.Culture) + " %",
        null => "—",
        _ => value.ToString() ?? ""
    };
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class RoleIconConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value switch
    {
        UserRole.SystemAdministrator => "",
        UserRole.TestAdministrator => "",
        UserRole.Teacher => "",
        _ => ""
    };
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class AuditBrushConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) =>
        Application.Current.FindResource(value is true ? "Brush.Success" : "Brush.Danger");
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>Bar height for the score distribution histogram (value 0..1 → 0..parameter px).</summary>
public sealed class ScaleConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) =>
        value is double d ? Math.Max(2, d * double.Parse(p as string ?? "100", CultureInfo.InvariantCulture)) : 2.0;
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class InitialsConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c)
    {
        var parts = (value as string ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(parts.Take(2).Select(x => char.ToUpperInvariant(x[0])));
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class AttemptStatusBrushConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => Application.Current.FindResource(value switch
    {
        AttemptStatus.InProgress => "Brush.AccentText",
        AttemptStatus.TimedOut => "Brush.Warning",
        _ => "Brush.TextMuted"
    });
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}

/// <summary>0 means "no limit" (attempts, uses) → "∞".</summary>
public sealed class UnlimitedConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c) => value is 0 ? "∞" : value?.ToString() ?? "";
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}
/// <summary>
/// Technical identifier → translated text using key "{parameter}{value}" (e.g. "AuditAction.LoginFailed").
/// Unknown identifiers are shown as they are.
/// </summary>
public sealed class KeyLocConverter : IValueConverter
{
    public object Convert(object? value, Type t, object? p, CultureInfo c)
    {
        if (value is not string id || id.Length == 0) return "";
        var key = $"{p}{id}";
        var text = L.T(key);
        return text == key ? id : text;
    }
    public object ConvertBack(object value, Type t, object? p, CultureInfo c) => throw new NotSupportedException();
}
